# PROTOTYPE helper (ReparoHome#84): print a retrofitted workflow's block tree, with each Event's UiPath activities.
#   python3 tree.py <file.xaml>
import sys, xml.etree.ElementTree as ET
R = '{clr-namespace:Reparo.UiPathBridge;assembly=Reparo.UiPathBridge.Activities}'
def local(t): return t.split('}')[-1]
def acts(e):
    out = []
    for k in e:
        n = local(k.tag)
        if '.' in n or n in ('Variable', 'ActivityAction', 'InArgument', 'OutArgument'): 
            if n.endswith(('.Try', '.Then', '.Else', '.Body', '.ActivityBody')) or n == 'ActivityAction': out += acts(k)
            continue
        if n in ('Sequence', 'TryCatch', 'RetryScope') and not k.get('DisplayName', '').strip(): out += acts(k)
        else: out.append(f"{n}" + (f" '{k.get('DisplayName')}'" if k.get('DisplayName') else ''))
    return out
def walk(e, d):
    for k in e:
        t = k.tag
        if t.startswith(R):
            n = t[len(R):]
            if '.' in n:
                if n.endswith('.Variables'):
                    print('  ' * d + 'Variables: ' + ', '.join(f"{v.get('Name')}:{v.get('{http://schemas.microsoft.com/winfx/2006/xaml}TypeArguments')}" for v in k))
                    continue
                print('  ' * d + n.split('.')[-1] + ':'); walk(k, d + 1); continue
            extra = ' '.join(f'{a}={k.get(a)}' for a in ('Condition', 'Over', 'Item', 'Expression', 'Value', 'CheckFirst', 'Instrumented') if k.get(a))
            if n in ('ReparoEvent', 'ReparoSubprocess'):
                print('  ' * d + f"{n[6:]} '{k.get('DisplayName')}' {extra}<- " + ', '.join(acts(k)))
            else:
                print('  ' * d + f"{n[6:]} '{k.get('DisplayName')}' {extra}"); walk(k, d + 1)
        elif '.' not in local(t) and any(x.tag.startswith(R) for x in k.iter()):
            print('  ' * d + f"[UiPath {local(t)} '{k.get('DisplayName')}']"); walk(k, d + 1)
        else:
            walk(k, d) if '.' in local(t) or local(t) in ('ActivityAction',) else None
walk(ET.parse(sys.argv[1]).getroot(), 0)
