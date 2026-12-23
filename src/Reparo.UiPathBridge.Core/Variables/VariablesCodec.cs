using System.Collections;
using System.Data;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security;
using System.Text.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;

namespace Reparo.UiPathBridge.Core;

public static class VariablesCodec
{
    // Made without JsonConvert.DefaultSettings, which the author's own code may have changed.
    private static readonly JsonSerializer Json = new();

    public static bool CanCarry(Type type) =>
        typeof(DataTable).IsAssignableFrom(type) || (type != typeof(object) && CanHold(type, new()));

    public static bool HoldsSecureString(Type type) =>
        type == typeof(SecureString)
        || (type.GetElementType() is { } item && HoldsSecureString(item))
        || type.GetGenericArguments().Any(HoldsSecureString)
        || type.GetProperties().Any(property => property.PropertyType == typeof(SecureString));

    /// <summary>The Variable with its value as JSON, or null when the JSON doesn't give the same value back.</summary>
    internal static CarriedVariable? Carry(VariableState variable)
    {
        try
        {
            var table = variable.Value as DataTable;
            if (!CanCarry(variable.Type) || table?.Columns.Cast<DataColumn>().All(column => CanHold(column.DataType, new())) == false)
            {
                return null;
            }

            var text = new StringWriter();
            Json.Serialize(text, variable.Value);
            var json = JsonDocument.Parse(text.ToString()).RootElement;
            var carried = new CarriedVariable(variable.Type, json, table?.Clone());
            return Same(variable.Value, ReadAs(carried, json), new()) ? carried : null;
        }
        catch (Exception)
        {
            // A class of the author's runs its own code here, which may throw anything.
            return null;
        }
    }

    /// <summary>The Variable's value in what Reparo returned. Throws when that doesn't convert to the Variable's type.</summary>
    internal static object? Read(CarriedVariable variable, JsonElement returned)
    {
        // Reparo reads a Decimal as a double, so a value it didn't change may come back with fewer digits.
        var unchanged = JToken.DeepEquals(JToken.ReadFrom(ReaderOf(returned)), JToken.ReadFrom(ReaderOf(variable.Json)));
        return ReadAs(variable, unchanged ? variable.Json : returned);
    }

    private static object? ReadAs(CarriedVariable variable, JsonElement json)
    {
        var reader = ReaderOf(json);
        if (variable.EmptyTable is null)
        {
            if (typeof(JToken).IsAssignableFrom(variable.Type))
            {
                // As JObject.Parse and UiPath's Deserialize JSON read it.
                reader.DateParseHandling = DateParseHandling.DateTime;
            }

            return Json.Deserialize(reader, variable.Type);
        }

        reader.FloatParseHandling = FloatParseHandling.Decimal;
        reader.Read();
        var table = (DataTable?)new DataTableConverter().ReadJson(reader, variable.Type, variable.EmptyTable.Clone(), Json);
        return table is null || table.Columns.Count == variable.EmptyTable.Columns.Count ? table : throw new JsonSerializationException("A column the table doesn't have");
    }

    // Newtonsoft would otherwise turn text that looks like a date into one, and write it back in another format.
    private static JsonTextReader ReaderOf(JsonElement json) => new(new StringReader(json.GetRawText())) { DateParseHandling = DateParseHandling.None };

    // Asked of the type and not only of the value: a SecureString that is still Nothing survives as JSON, and reading the
    // properties of a live handle may do something.
    private static bool CanHold(Type type, HashSet<Type> seen)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(object) || !seen.Add(type))
        {
            return true;
        }

        return !typeof(IDisposable).IsAssignableFrom(type) && Json.ContractResolver.ResolveContract(type) switch
        {
            JsonPrimitiveContract or JsonStringContract or JsonLinqContract => true,
            JsonArrayContract array => CanHold(array.CollectionItemType ?? typeof(object), seen) && CanHoldAll(AddedFieldsOf(type)),
            JsonDictionaryContract dictionary => CanHold(dictionary.DictionaryKeyType!, seen) && CanHold(dictionary.DictionaryValueType!, seen) && CanHoldAll(AddedFieldsOf(type)),
            JsonObjectContract item => !type.IsAbstract && item.Properties.All(property => CanHold(property.PropertyType!, seen)) && CanHoldAll(FieldsOf(type)),
            _ => false,
        };

        bool CanHoldAll(IEnumerable<FieldInfo> fields) => fields.All(field => CanHold(field.FieldType, seen));
    }

    private static bool Same(object? one, object? other, HashSet<Pair> seen)
    {
        if (one is null || other is null)
        {
            return one == other;
        }

        var type = one.GetType();
        if (type != other.GetType())
        {
            return false;
        }

        if (one is string)
        {
            return one.Equals(other);
        }

        if (one is JToken token)
        {
            return JToken.DeepEquals(token, (JToken)other);
        }

        if (one is not (IEnumerable or DataTable) && Json.ContractResolver.ResolveContract(type) is not JsonObjectContract)
        {
            return one.Equals(other);
        }

        if (!type.IsValueType && !seen.Add(new(one, other)))
        {
            return true;
        }

        return (one, other) switch
        {
            (DataTable table, DataTable otherTable) => SameItems(RowsOf(table), RowsOf(otherTable), seen),
            (IEnumerable items, IEnumerable otherItems) => SameItems(items, otherItems, seen)
                && Equals(ComparerOf(items), ComparerOf(otherItems))
                && SameFields(AddedFieldsOf(type)),
            _ => SameFields(FieldsOf(type)),
        };

        bool SameFields(IEnumerable<FieldInfo> fields) => fields.All(field => Same(field.GetValue(one), field.GetValue(other), seen));
    }

    private static bool SameItems(IEnumerable items, IEnumerable others, HashSet<Pair> seen)
    {
        var (all, allOthers) = (items.Cast<object?>().ToList(), others.Cast<object?>().ToList());
        return all.Count == allOthers.Count && all.Zip(allOthers).All(pair => Same(pair.First, pair.Second, seen));
    }

    private static IEnumerable<object?[]> RowsOf(DataTable table) => table.Rows.Cast<DataRow>().Select(row => row.ItemArray);

    // A Dictionary or a HashSet that ignores case finds other items once it has lost its comparer.
    private static object? ComparerOf(IEnumerable items) => items.GetType().GetProperty("Comparer")?.GetValue(items);

    // A collection's own fields, such as a List's capacity, may differ while its items are the same. Those a class derived
    // from it adds are lost, since Newtonsoft writes only the items.
    private static IEnumerable<FieldInfo> AddedFieldsOf(Type collection) =>
        FieldsOf(collection).Where(field => field.DeclaringType!.Namespace?.Split('.')[0] != nameof(System));

    private static IEnumerable<FieldInfo> FieldsOf(Type? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                yield return field;
            }
        }
    }

    private readonly record struct Pair(object One, object Other)
    {
        public bool Equals(Pair pair) => ReferenceEquals(One, pair.One) && ReferenceEquals(Other, pair.Other);

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(One), RuntimeHelpers.GetHashCode(Other));
    }
}
