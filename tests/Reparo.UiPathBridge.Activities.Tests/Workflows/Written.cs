using System.Activities;
using System.Activities.Expressions;

namespace Reparo.UiPathBridge.Activities.Tests;

// Reparo For Each goes by an expression's text and never by its value.
internal sealed class Written<T> : CodeActivity<T>, ITextExpression
{
    public Written(string text) => ExpressionText = text;

    public string ExpressionText { get; }

    public string Language => "VB";

    public System.Linq.Expressions.Expression GetExpressionTree() => throw new NotSupportedException();

    protected override T Execute(CodeActivityContext context) => default!;
}
