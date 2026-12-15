using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Xml;

namespace Reparo.UiPathBridge.Activities.Tests;

// UiPath's exception types, made at run time under their full names and base types, as the reflection dump of the
// UiPath packages shows them. The Bridge reads every UiPath type by name.
internal static class StandIn
{
    private static readonly ModuleBuilder Module =
        AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("StandIns"), AssemblyBuilderAccess.Run).DefineDynamicModule("StandIns");

    private static readonly Dictionary<string, Type> Types = new[]
    {
        typeof(AggregateException), typeof(COMException), typeof(DirectoryNotFoundException), typeof(FormatException), typeof(HttpRequestException),
        typeof(InvalidCastException), typeof(IOException), typeof(SocketException), typeof(WebException), typeof(XmlException),
    }.ToDictionary(type => type.FullName!);

    // The last base derives from Exception unless it's a .NET type.
    public static Exception Of(string typeThenItsBases, Exception? inner = null, string message = "stand-in")
    {
        var type = TypeOf(typeThenItsBases.Split(" < "));
        return inner is null ? (Exception)Activator.CreateInstance(type)! : (Exception)Activator.CreateInstance(type, message, inner)!;
    }

    private static Type TypeOf(string[] chain)
    {
        lock (Types)
        {
            if (Types.TryGetValue(chain[0], out var known))
            {
                return known;
            }

            var parent = chain.Length == 1 ? typeof(Exception) : TypeOf(chain[1..]);
            var builder = Module.DefineType(chain[0], TypeAttributes.Public | TypeAttributes.Class, parent);
            Constructor(builder, parent, Type.EmptyTypes);
            Constructor(builder, parent, new[] { typeof(string), typeof(Exception) });
            var type = builder.CreateType()!;
            Types.Add(chain[0], type);
            return type;
        }
    }

    private static void Constructor(TypeBuilder builder, Type parent, Type[] parameters)
    {
        var il = builder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, parameters).GetILGenerator();
        for (var argument = 0; argument <= parameters.Length; argument++)
        {
            il.Emit(OpCodes.Ldarg, (short)argument);
        }

        il.Emit(OpCodes.Call, parent.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, parameters)!);
        il.Emit(OpCodes.Ret);
    }
}
