using System.Activities;
using System.Activities.Statements;
using System.Activities.Validation;

namespace Reparo.UiPathBridge.Activities;

internal sealed class ValidationRun : NativeActivity
{
    private readonly InArgument<ReparoBlock> block;
    private readonly InArgument<IEnumerable<Activity>> parents;

    private ValidationRun(DelegateInArgument<ReparoBlock> block, Variable<IEnumerable<Activity>> parents) =>
        (this.block, this.parents) = (new(block), new(parents));

    public static Constraint Constraint()
    {
        var block = new DelegateInArgument<ReparoBlock>();
        var validation = new DelegateInArgument<ValidationContext>();
        var parents = new Variable<IEnumerable<Activity>>();
        return new Constraint<ReparoBlock>
        {
            Body = new ActivityAction<ReparoBlock, ValidationContext>
            {
                Argument1 = block,
                Argument2 = validation,
                Handler = new Sequence
                {
                    Variables = { parents },
                    Activities = { new GetParentChain { ValidationContext = validation, Result = parents }, new ValidationRun(block, parents) },
                },
            },
        };
    }

    protected override void CacheMetadata(NativeActivityMetadata metadata)
    {
        Declare(block, nameof(block));
        Declare(parents, nameof(parents));

        void Declare(Argument argument, string name)
        {
            var declared = new RuntimeArgument(name, argument.ArgumentType, ArgumentDirection.In);
            metadata.Bind(argument, declared);
            metadata.AddArgument(declared);
        }
    }

    protected override void Execute(NativeActivityContext context)
    {
        foreach (var problem in ValidationRules.Check(block.Get(context), parents.Get(context).ToList()))
        {
            Constraint<ReparoBlock>.AddValidationError(context, problem);
        }
    }
}
