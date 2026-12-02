# PROTOTYPE input generator for ReparoHome#84 (retrofit). A REFramework Process.xaml as an author would have filled it
# in, with no Reparo block, plus a small invoked file:
#   python3 gen84.py <template Process.xaml> <outdir>
# writes <outdir>/Framework/Process.xaml and <outdir>/Steps/Notify.xaml.
# The body uses one of each shape the retrofit has to handle: a Use Application card, a Do While, a Try Catch around
# two clicks, a Switch, a For Each over an expression with a Break, a Retry Scope around one click, a secure PIN, an
# Invoke Workflow File, a Parallel (refused), Variables with Defaults in inner scopes and a name clash.
import sys, os, uuid
ids = {}
def idref(kind):
    ids[kind] = ids.get(kind, 0) + 1
    return f'sap2010:WorkflowViewState.IdRef="{kind}_{ids[kind]}"'
def esc(s): return s.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;').replace('"', '&quot;')
def vb(e): return esc('[' + e + ']')
EXE = 'C:\\Users\\reparo\\UiPath\\reparo\\proto48\\app\\SpendApp.exe'
APP = "<wnd app='spendapp.exe' title='Spending requests' />"
G = str(uuid.uuid4())

def log(msg, level="Info"): return f'<ui:LogMessage DisplayName="Log {esc(msg)}" {idref("LogMessage")} Level="{level}" Message="{vb(chr(34) + msg + chr(34))}" />'
def assign(to, typ, e, name=None): return f'<Assign DisplayName="{esc(name or "Assign " + to)}" {idref("Assign")}><Assign.To><OutArgument x:TypeArguments="{typ}">[{to}]</OutArgument></Assign.To><Assign.Value><InArgument x:TypeArguments="{typ}">{vb(e)}</InArgument></Assign.Value></Assign>'
def seq(*inner, name=None, variables=()):
    dn = f' DisplayName="{esc(name)}"' if name else ''
    v = ('<Sequence.Variables>' + ''.join(variables) + '</Sequence.Variables>') if variables else ''
    return f'<Sequence{dn} {idref("Sequence")}>{v}\n' + '\n'.join(inner) + '\n</Sequence>'
def var(typ, name, default=None):
    d = f' Default="{esc(default)}"' if default else ''
    return f'<Variable x:TypeArguments="{typ}" Name="{name}"{d} />'
def target(ctrl):
    return f'<uix:TargetAnchorable ElementType="Button" FullSelectorArgument="{esc(f"<wnd ctrlname={chr(39)}{ctrl}{chr(39)} />")}" Guid="{uuid.uuid4()}" ScopeSelectorArgument="{esc(APP)}" SearchSteps="Selector" />'
def click(name, ctrl):
    return f'<uix:NClick ActivateBefore="True" ClickType="Single" DisplayName="{esc(name)}" {idref("NClick")} KeyModifiers="None" MouseButton="Left" ScopeIdentifier="{G}"><uix:NClick.Target>{target(ctrl)}</uix:NClick.Target></uix:NClick>'
def gettext(name, ctrl, to):
    return f'<uix:NGetText DisplayName="{esc(name)}" {idref("NGetText")} ScopeIdentifier="{G}"><uix:NGetText.Text><OutArgument x:TypeArguments="x:String">[{to}]</OutArgument></uix:NGetText.Text><uix:NGetText.Target>{target(ctrl)}</uix:NGetText.Target></uix:NGetText>'
def typeinto(name, ctrl, text=None, secure=None):
    t = f' Text="{vb(text)}"' if text else ''
    s = f'<uix:NTypeInto.SecureText><InArgument x:TypeArguments="ss:SecureString">[{secure}]</InArgument></uix:NTypeInto.SecureText>' if secure else ''
    return f'<uix:NTypeInto ActivateBefore="True" ClickBeforeMode="Single" DisplayName="{esc(name)}" EmptyFieldMode="SingleLine" {idref("NTypeInto")} ScopeIdentifier="{G}"{t}>{s}<uix:NTypeInto.Target>{target(ctrl)}</uix:NTypeInto.Target></uix:NTypeInto>'
def card(name, body):
    return f'''<uix:NApplicationCard AttachMode="ByInstance" DisplayName="{esc(name)}" HealingAgentBehavior="Job" OpenMode="IfNotOpen" {idref("NApplicationCard")} ScopeGuid="{G}">
  <uix:NApplicationCard.Body><ActivityAction x:TypeArguments="x:Object"><ActivityAction.Argument><DelegateInArgument x:TypeArguments="x:Object" Name="WSSessionData" /></ActivityAction.Argument>
  {body}
  </ActivityAction></uix:NApplicationCard.Body>
  <uix:NApplicationCard.TargetApp><uix:TargetApp FilePath="{EXE}" Selector="{esc(APP)}" /></uix:NApplicationCard.TargetApp>
</uix:NApplicationCard>'''
def if_(name, cond, then, els=None):
    e = f'<If.Else>{els}</If.Else>' if els else ''
    return f'<If Condition="{vb(cond)}" DisplayName="{esc(name)}" {idref("If")}><If.Then>{then}</If.Then>{e}</If>'
def dowhile(name, cond, body):
    return f'<DoWhile Condition="{vb(cond)}" DisplayName="{esc(name)}" {idref("DoWhile")}>{body}</DoWhile>'
def trycatch(name, body, handler):
    return (f'<TryCatch DisplayName="{esc(name)}" {idref("TryCatch")}><TryCatch.Try>{body}</TryCatch.Try><TryCatch.Catches>'
            f'<Catch x:TypeArguments="s:Exception" {idref("Catch")}><ActivityAction x:TypeArguments="s:Exception"><ActivityAction.Argument><DelegateInArgument x:TypeArguments="s:Exception" Name="exception" /></ActivityAction.Argument>{handler}</ActivityAction></Catch>'
            '</TryCatch.Catches></TryCatch>')
def throw_bre(msg): return f'<Throw DisplayName="Throw BusinessRuleException" {idref("Throw")} Exception="{vb("New BusinessRuleException(" + chr(34) + msg + chr(34) + ")")}" />'
def switch(name, typ, expr, cases, default):
    cs = ''.join(f'<Sequence x:Key="{esc(k)}" DisplayName="{esc(n)}" {idref("Sequence")}>{b}</Sequence>' for k, n, b in cases)
    return f'<Switch x:TypeArguments="{typ}" DisplayName="{esc(name)}" Expression="{vb(expr)}" {idref("Switch")}><Switch.Default>{default}</Switch.Default>{cs}</Switch>'
def foreach(name, typ, values, item, body):
    return (f'<ui:ForEach x:TypeArguments="{typ}" CurrentIndex="{{x:Null}}" DisplayName="{esc(name)}" {idref("ForEach")} Values="{vb(values)}"><ui:ForEach.Body>'
            f'<ActivityAction x:TypeArguments="{typ}"><ActivityAction.Argument><DelegateInArgument x:TypeArguments="{typ}" Name="{item}" /></ActivityAction.Argument>{body}</ActivityAction></ui:ForEach.Body></ui:ForEach>')
def brk(): return f'<ui:Break DisplayName="Break" {idref("Break")} />'
def retry(name, body):
    return (f'<ui:RetryScope DisplayName="{esc(name)}" {idref("RetryScope")} NumberOfRetries="3" RetryInterval="00:00:02"><ui:RetryScope.ActivityBody>'
            f'<ActivityAction>{body}</ActivityAction></ui:RetryScope.ActivityBody><ui:RetryScope.Condition><ActivityFunc x:TypeArguments="x:Boolean" /></ui:RetryScope.Condition></ui:RetryScope>')
def invoke(name, path):
    return f'<ui:InvokeWorkflowFile ArgumentsVariable="{{x:Null}}" ContinueOnError="{{x:Null}}" DisplayName="{esc(name)}" {idref("InvokeWorkflowFile")} UnSafe="False" WorkflowFileName="{path}"><ui:InvokeWorkflowFile.Arguments><scg:Dictionary x:TypeArguments="x:String, Argument" /></ui:InvokeWorkflowFile.Arguments></ui:InvokeWorkflowFile>'
def parallel(name, *branches): return f'<Parallel DisplayName="{esc(name)}" {idref("Parallel")}>' + ''.join(branches) + '</Parallel>'

def body():
    return seq(
        log("Started Process"),
        card("Use SpendApp", seq(
            seq(
                dowhile("Page through the list", "Not found AndAlso page < 5", seq(
                    gettext("Get Text request list", "RequestList", "listing"),
                    assign("found", "x:Boolean", "listing.Contains(requestId)"),
                    if_("not on this page", "Not found", seq(click("Click Next page", "Nextpage"), assign("page", "x:Int32", "page + 1"))),
                )),
                name="Find the request", variables=[var('x:Int32', 'page', '1'), var('x:Boolean', 'found'), var('x:String', 'listing')]),
            trycatch("Open, or report it missing",
                seq(click("Click Open request", "Openrequest"), click("Click Details tab", "Details")),
                seq(log("Request not found", "Warn"), throw_bre("Request not found"))),
            seq(gettext("Get Text amount", "Amount", "raw"), assign("amount", "x:Int32", "CInt(raw)"), gettext("Get Text category", "Category", "category"),
                name="Read the request", variables=[var('x:String', 'raw')]),
            switch("By category", "x:String", "category",
                [("Travel", "Travel approval", click("Click Approve", "Approve")),
                 ("Hardware", "Hardware approval", typeinto("Type Asset tag", "Assettag", text="\"HW-\" & requestId") + click("Click Approve", "Approve"))],
                click("Click Escalate", "Escalate")),
            foreach("Each attachment", "x:String", 'attachments.Split(","c)', "attachment", seq(
                if_("no attachment", 'attachment = ""', brk()),
                click("Click Open attachment", "Openattachment"),
                '<Delay Duration="00:00:01" ' + idref("Delay") + ' />')),
            retry("Save, retrying", click("Click Save", "Save")),
            seq(typeinto("Type PIN", "Pin", secure="pin"), click("Click Sign", "Sign"), name="Sign"),
        )),
        seq(assign("raw", "x:Int32", "amount * 100"), log("Total logged"), name="Log the total", variables=[var('x:Int32', 'raw')]),
        invoke("Invoke Notify.xaml", "Steps\\Notify.xaml"),
        parallel("Notify both", log("to finance"), log("to the requester")),
        name="Process",
        variables=[var('x:String', 'requestId', '[in_TransactionItem.SpecificContent("RequestId").ToString]'), var('x:Int32', 'amount'),
                   var('x:String', 'category'), var('x:String', 'attachments', '[in_TransactionItem.SpecificContent("Attachments").ToString]'),
                   var('ss:SecureString', 'pin', '[New System.Net.NetworkCredential("", in_Config("SignPin").ToString).SecurePassword]')])

XMLNS = ('xmlns:uix="http://schemas.uipath.com/workflow/activities/uix" xmlns:s="clr-namespace:System;assembly=System.Private.CoreLib" '
         'xmlns:ss="clr-namespace:System.Security;assembly=System.Private.CoreLib" ')
NS = ['UiPath.UIAutomationNext.Enums', 'UiPath.UIAutomationNext.Activities', 'UiPath.UIAutomationCore.Contracts', 'UiPath.UIAutomationNext.Contracts', 'System.Security']
REFS = ['UiPath.UIAutomationNext', 'UiPath.UIAutomationCore', 'UiPath.UIAutomationNext.Activities', 'System.Net.Primitives', 'System.Runtime']

def main(template, out):
    t = open(template, encoding='utf-8-sig').read()
    head = t[:t.index('  <Sequence ')]
    head = head.replace('xmlns:x=', XMLNS + 'xmlns:x=', 1)
    lists = head.split('</scg:List>')
    lists[0] += ''.join(f'  <x:String>{n}</x:String>\n    ' for n in NS)
    lists[1] += ''.join(f'  <AssemblyReference>{r}</AssemblyReference>\n    ' for r in REFS)
    head = '</scg:List>'.join(lists)
    os.makedirs(os.path.join(out, 'Framework'), exist_ok=True)
    open(os.path.join(out, 'Framework', 'Process.xaml'), 'w', encoding='utf-8').write(head + body() + '\n</Activity>\n')
    # Steps/Notify.xaml: the same header, no arguments, one Log.
    ids.clear()
    nh = head.replace('x:Class="Process"', 'x:Class="Notify"')
    nh = nh[:nh.index('  <x:Members>')] + nh[nh.index('</x:Members>') + len('</x:Members>\n'):]
    os.makedirs(os.path.join(out, 'Steps'), exist_ok=True)
    open(os.path.join(out, 'Steps', 'Notify.xaml'), 'w', encoding='utf-8').write(nh + seq(log("notified"), name="Notify") + '\n</Activity>\n')

main(sys.argv[1], sys.argv[2])
