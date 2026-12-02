# PROTOTYPE generator for ReparoHome#83 (Studio authoring). Writes the demo project's workflow files:
#   python3 gen83.py header.xaml <outdir>
# Main.xaml    a well-formed Process: every block, a card around Reparo Activities, a Secret Event, two Subprocesses.
# Bad.xaml     one of each mistake the Studio checks catch, labelled with the message it should get.
# Report.xaml  an instrumented file (its own Reparo Process); Helper.xaml an uninstrumented one.
import sys, uuid, os
ids = {}
def idref(kind):
    ids[kind] = ids.get(kind, 0) + 1
    return f'sap2010:WorkflowViewState.IdRef="{kind}_{ids[kind]}"'
def esc(s): return s.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;').replace('"', '&quot;')
ROOT = 'C:\\Users\\reparo\\UiPath\\reparo\\proto48'
EXE = ROOT + '\\app\\SpendApp.exe'
APP = "<wnd app='spendapp.exe' title='Spending requests' />"
G = str(uuid.uuid4())

def vb(e): return esc('[' + e + ']')
def log(msg): return f'<ui:LogMessage DisplayName="Log {esc(msg)}" {idref("LogMessage")} Level="Info" Message="{vb(chr(34) + msg + chr(34))}" />'
def assign(to, typ, e): return f'<Assign DisplayName="Assign {to}" {idref("Assign")}><Assign.To><OutArgument x:TypeArguments="{typ}">[{to}]</OutArgument></Assign.To><Assign.Value><InArgument x:TypeArguments="{typ}">{vb(e)}</InArgument></Assign.Value></Assign>'
def seq(*inner, name=None):
    dn = f' DisplayName="{esc(name)}"' if name else ''
    return f'<Sequence{dn} {idref("Sequence")}>\n' + '\n'.join(inner) + '\n</Sequence>'

def target(ctrl):
    return f'<uix:TargetAnchorable ElementType="Button" FullSelectorArgument="{esc(f"<wnd ctrlname={chr(39)}{ctrl}{chr(39)} />")}" Guid="{uuid.uuid4()}" ScopeSelectorArgument="{esc(APP)}" SearchSteps="Selector" Version="V6" />'
def click(name, ctrl):
    return f'<uix:NClick ActivateBefore="True" ClickType="Single" DisplayName="{esc(name)}" {idref("NClick")} KeyModifiers="None" MouseButton="Left" ScopeIdentifier="{G}" Timeout="3" Version="V5"><uix:NClick.Target>{target(ctrl)}</uix:NClick.Target></uix:NClick>'
def gettext(name, ctrl, to):
    return f'<uix:NGetText DisplayName="{esc(name)}" {idref("NGetText")} ScopeIdentifier="{G}" Version="V5"><uix:NGetText.Text><OutArgument x:TypeArguments="x:String">[{to}]</OutArgument></uix:NGetText.Text><uix:NGetText.Target>{target(ctrl)}</uix:NGetText.Target></uix:NGetText>'
def typeinto(name, ctrl, text=None, secure=None):
    t = f' Text="{vb(text)}"' if text else ''
    s = f'<uix:NTypeInto.SecureText><InArgument x:TypeArguments="ss:SecureString">[{secure}]</InArgument></uix:NTypeInto.SecureText>' if secure else ''
    return f'<uix:NTypeInto ActivateBefore="True" ClickBeforeMode="Single" DisplayName="{esc(name)}" EmptyFieldMode="SingleLine" {idref("NTypeInto")} ScopeIdentifier="{G}"{t} Version="V5">{s}<uix:NTypeInto.Target>{target(ctrl)}</uix:NTypeInto.Target></uix:NTypeInto>'

def event(name, *body, secret=False, recoverable=None):
    attrs = (' Secret="True"' if secret else '') + (f' Recoverable="{vb(recoverable)}"' if recoverable else '')
    inner = body[0] if len(body) == 1 else seq(*body)
    return f'<r:ReparoEvent DisplayName="{esc(name)}" {idref("ReparoEvent")}{attrs}>\n{inner}\n</r:ReparoEvent>'
def subprocess(name, inner, instrumented):
    return f'<r:ReparoSubprocess DisplayName="{esc(name)}" Instrumented="{instrumented}" {idref("ReparoSubprocess")}>\n{inner}\n</r:ReparoSubprocess>'
def invoke(name, path_attr, isolated=False):
    return f'<ui:InvokeWorkflowFile ArgumentsVariable="{{x:Null}}" ContinueOnError="{{x:Null}}" DisplayName="{esc(name)}" {idref("InvokeWorkflowFile")} UnSafe="{isolated}" WorkflowFileName="{path_attr}"><ui:InvokeWorkflowFile.Arguments><scg:Dictionary x:TypeArguments="x:String, Argument" /></ui:InvokeWorkflowFile.Arguments></ui:InvokeWorkflowFile>'
def activity(name, *events, recoverable=None, task=None):
    attrs = (f' Recoverable="{vb(recoverable)}"' if recoverable else '') + (f' RecoveryTask="{vb(chr(34) + task + chr(34))}"' if task else '')
    return f'<r:ReparoActivity DisplayName="{esc(name)}" {idref("ReparoActivity")}{attrs}>\n' + '\n'.join(events) + '\n</r:ReparoActivity>'
def foreach(name, over, item, *nodes):
    return f'<r:ReparoForEach DisplayName="{esc(name)}" Over="{over}" Item="{item}" {idref("ReparoForEach")}>\n' + '\n'.join(nodes) + '\n</r:ReparoForEach>'
def rif(name, cond, then, els):
    t = f'<r:ReparoIf.Then>{"".join(then)}</r:ReparoIf.Then>' if then else ''
    e = f'<r:ReparoIf.Else>{"".join(els)}</r:ReparoIf.Else>' if els else ''
    return f'<r:ReparoIf DisplayName="{esc(name)}" Condition="{vb(cond)}" {idref("ReparoIf")}>{t}{e}</r:ReparoIf>'
def card(name, body, open_mode="Never", close_mode=None):
    cm = f' CloseMode="{close_mode}"' if close_mode else ''
    return f'''<uix:NApplicationCard AttachMode="ByInstance" DisplayName="{esc(name)}" HealingAgentBehavior="Job" OpenMode="{open_mode}"{cm} {idref("NApplicationCard")} ScopeGuid="{G}" Version="V2">
  <uix:NApplicationCard.Body><ActivityAction x:TypeArguments="x:Object"><ActivityAction.Argument><DelegateInArgument x:TypeArguments="x:Object" Name="WSSessionData" /></ActivityAction.Argument>
  {body}
  </ActivityAction></uix:NApplicationCard.Body>
  <uix:NApplicationCard.TargetApp><uix:TargetApp FilePath="{EXE}" Selector="{esc(APP)}" Version="V3" /></uix:NApplicationCard.TargetApp>
</uix:NApplicationCard>'''
def process(name, variables, nodes, case_id=None):
    c = f' CaseId="{vb(case_id)}"' if case_id else ''
    return (f'<r:ReparoProcess DisplayName="{esc(name)}" {idref("ReparoProcess")}{c}>\n<r:ReparoProcess.Variables>\n' + '\n'.join(variables)
            + '\n</r:ReparoProcess.Variables>\n' + '\n'.join(nodes) + '\n</r:ReparoProcess>')
def var(typ, name, default=None):
    d = f' Default="{vb(default)}"' if default else ''
    return f'  <Variable x:TypeArguments="{typ}" Name="{name}"{d} />'

def wrap(header, body, members=True):
    h = open(header).read()
    if not members:
        h = h.replace('  <x:Members>\n    <x:Property Name="app_args" Type="InArgument(x:String)" />\n  </x:Members>\n', '')
    return h.replace('@@BODY@@', body)

def main(header, out):
    V = [var('scg:List(x:String)', 'reqs', 'New List(Of String) From {"102", "104"}'), var('x:String', 'req'),
         var('x:Int32', 'budget', '500'), var('x:String', 'amount'), var('ss:SecureString', 'password')]
    nodes = [
        activity("Open SpendApp", event("Start SpendApp", assign("budget", "x:Int32", "budget"))),
        card("Use SpendApp", seq(
            foreach("Each request", "reqs", "req",
                activity("Handle the request",
                    event("Open the request", click("Click Open request", "Openrequest102")),
                    event("Read the amount", gettext("Get amount", "Amount", "amount")),
                    rif("Within budget?", "CInt(amount) <= budget",
                        [event("Approve", click("Click Approve", "Approve"))],
                        [event("Reject", click("Click Reject", "Reject"))]),
                    event("Go back", click("Click Back", "Backtorequests")),
                    recoverable="budget > 0", task="Approve or reject each pending request")),
            activity("Sign the batch",
                event("Type the PIN", typeinto("Type PIN", "Pin", secure="password")),
                event("Type the signer", typeinto("Type signer", "Signer", text='"finance-bot"'), secret=True),
                event("Confirm", click("Click Confirm", "Confirm"))),
            name="Card body")),
        activity("Report",
            subprocess("Run Report.xaml", invoke("Invoke Report.xaml", "Report.xaml"), True),
            subprocess("Run Helper.xaml", invoke("Invoke Helper.xaml", "Helper.xaml"), False)),
    ]
    open(os.path.join(out, 'Main.xaml'), 'w').write(wrap(header, process("Approve spending requests", V, nodes, case_id='"batch-" & Now.ToString("yyyyMMdd")')))

    ids.clear()
    open(os.path.join(out, 'Report.xaml'), 'w').write(wrap(header, process("Write the report", [var('x:String', 'path')],
        [activity("Save", event("Note it", log("report saved")))]), members=False))
    ids.clear()
    open(os.path.join(out, 'Helper.xaml'), 'w').write(wrap(header, seq(log("helper ran"), name="Helper"), members=False))

    ids.clear()
    BV = [var('scg:List(x:String)', 'reqs', 'New List(Of String) From {"102"}'), var('x:String', 'req'), var('x:Int32', 'n'),
          var('x:Int32', 'budget', '500'), var('ui:UiElement', 'approveButton'), var('x:Object', 'anything'), var('ss:SecureString', 'pin')]
    bad = [
        log("E1 outside any Reparo Event"),
        event("E2 Event outside a Reparo Activity", log("x")),
        activity("Body mistakes",
            event("E3 a UiPath If in an Event's body", f'<If Condition="[budget &gt; 0]" {idref("If")}><If.Then>{log("then")}</If.Then></If>'),
            event("E4 Invoke Workflow File in a plain Event", invoke("Invoke Helper.xaml", "Helper.xaml")),
            event("E5 a card inside an Event", card("Use SpendApp inside", click("Click Approve", "Approve"))),
            event("W1 two actions in one Event", click("Click Approve", "Approve"), click("Click Back", "Backtorequests")),
            event("W2 a Secret Event that uses a sent Variable", typeinto("Type budget", "Budget", text="budget.ToString"), secret=True),
            event("ok: a Try Catch fallback is still two actions (W1 again)",
                f'<TryCatch {idref("TryCatch")}><TryCatch.Try>{click("Click Approve", "Approve")}</TryCatch.Try><TryCatch.Catches><Catch x:TypeArguments="s:Exception" {idref("Catch")}><ActivityAction x:TypeArguments="s:Exception"><ActivityAction.Argument><DelegateInArgument x:TypeArguments="s:Exception" Name="ex" /></ActivityAction.Argument>{click("Click Approve again", "Approve2")}</ActivityAction></Catch></TryCatch.Catches></TryCatch>'),
        ),
        activity("E6 a UiPath activity loose in a Reparo Activity", log("loose")),
        activity("Subprocess mistakes",
            subprocess("E7 Instrumented off, but Report.xaml has a Reparo Process", invoke("Invoke Report.xaml", "Report.xaml"), False),
            subprocess("E8 Instrumented on, but Helper.xaml has none", invoke("Invoke Helper.xaml", "Helper.xaml"), True),
            subprocess("W3 an expression path", invoke("Invoke by expression", vb('"Rep" & "ort.xaml"')), True),
            subprocess("W4 uninstrumented and Isolated", invoke("Invoke Helper.xaml isolated", "Helper.xaml", isolated=True), False),
            subprocess("E9 two activities in a Subprocess", seq(log("before"), invoke("Invoke Helper.xaml", "Helper.xaml")), False)),
        foreach("E10 For Each over a non-list", "n", "req", activity("Inside", event("Note", log("x")))),
        foreach("E11 For Each item of the wrong type", "reqs", "n", activity("Inside 2", event("Note 2", log("x")))),
        activity("Recoverable shown on the block", event("Not recoverable on retries", log("x"), recoverable="n = 0")),
    ]
    stray = activity("E12 a Reparo Activity outside any Reparo Process", event("Stray", log("x")))
    body = seq(stray, process("Bad: one of each mistake (W5 on approveButton and anything)", BV, bad), name="Bad")
    open(os.path.join(out, 'Bad.xaml'), 'w').write(wrap(header, body, members=False))

main(sys.argv[1], sys.argv[2])
