using System.Globalization;

namespace SpendApp;

internal sealed class SpendingForm : Form
{
    private const int Budget = 1000;
    private const string Pin = "made-up-pin-7315";

    private static readonly Dictionary<string, int> Amounts = new() { ["104"] = 300, ["105"] = 200, ["106"] = 600 };

    private readonly string? hiddenApproval;
    private readonly string? behindSearch;
    private readonly bool slow;
    private readonly bool list;
    private readonly HashSet<string> approved = new();
    private readonly HashSet<string> rejected = new();
    private readonly List<Control> replaced = new();
    private readonly FlowLayoutPanel page = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
    private readonly Label remainingBudget = new() { Name = "RemainingBudget", Text = Budget.ToString(CultureInfo.InvariantCulture), Dock = DockStyle.Top };

    // The changed UI hides one approval: the only one in a single request, the second one of the list, so that the
    // failure comes inside the Process's loop.
    public SpendingForm(string title, bool changedUi, bool slow, bool decision, bool list, bool pin, string? behindSearch)
    {
        hiddenApproval = changedUi ? (list ? "105" : "104") : null;
        this.behindSearch = behindSearch;
        this.slow = slow;
        this.list = list;
        Text = title;
        ClientSize = new Size(500, 300);
        Controls.Add(page);
        Controls.Add(remainingBudget);
        Show(decision ? DecisionForm() : pin ? SignInPage() : FirstPage());
    }

    private Control FirstPage() => list ? RequestList() : ButtonFor("Open request 104", () => ShowRequest("104"));

    private FlowLayoutPanel SignInPage()
    {
        var typed = PinBox();
        var form = new FlowLayoutPanel { Name = "SignIn", FlowDirection = FlowDirection.TopDown, AutoSize = true };
        form.Controls.Add(typed);
        form.Controls.Add(ButtonFor("Sign in", () =>
        {
            if (typed.Text == Pin)
            {
                Show(FirstPage());
            }
        }));
        return form;
    }

    private static TextBox PinBox() => new() { Name = "Pin", Width = 200, UseSystemPasswordChar = true };

    private static FlowLayoutPanel DecisionForm()
    {
        var form = new FlowLayoutPanel { Name = "Decision", FlowDirection = FlowDirection.TopDown, AutoSize = true };
        form.Controls.Add(new TextBox { Name = "Reason", Width = 200 });
        form.Controls.Add(new CheckBox { Name = "Urgent", Text = "Urgent", AutoSize = true });
        form.Controls.Add(PinBox());
        return form;
    }

    private FlowLayoutPanel RequestList()
    {
        var pending = Amounts.Keys.Where(request => !approved.Contains(request) && !rejected.Contains(request)).ToList();
        var requests = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        requests.Controls.Add(new Label { Name = "Pending", Text = string.Join(' ', pending), AutoSize = true });
        foreach (var request in pending)
        {
            var open = ButtonFor("Open request " + request, () => ShowRequest(request));
            requests.Controls.Add(open.Text == behindSearch ? SearchFor(open) : open);
        }

        return requests;
    }

    private void ShowRequest(string request)
    {
        var approve = ButtonFor("Approve", () => Decide(request, approved));
        if (slow)
        {
            ShowLater(approve);
            return;
        }

        var action = request == hiddenApproval || approve.Text == behindSearch ? SearchFor(approve) : approve;
        Show(list ? RequestPage(request, action) : action);
    }

    private FlowLayoutPanel RequestPage(string request, Control approve)
    {
        var details = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        details.Controls.Add(new Label { Name = "Amount", Text = Amounts[request].ToString(CultureInfo.InvariantCulture), AutoSize = true });
        details.Controls.Add(approve);
        details.Controls.Add(ButtonFor("Reject", () => Decide(request, rejected)));
        return details;
    }

    private void Decide(string request, HashSet<string> decided)
    {
        decided.Add(request);
        remainingBudget.Text = (Budget - approved.Sum(done => Amounts[done])).ToString(CultureInfo.InvariantCulture);
        if (list)
        {
            Show(RequestList());
        }
    }

    // A slow app shows the action only after a while, so a click with a short timeout fails until it does.
    private void ShowLater(Control control)
    {
        Show(new Label { Text = "Loading the request...", AutoSize = true });
        var timer = new System.Windows.Forms.Timer { Interval = 3000 };
        timer.Tick += (_, _) =>
        {
            timer.Dispose();
            Show(control);
        };
        timer.Start();
    }

    // Controls.Clear alone keeps an old page's windows alive, and UiPath then clicks a button that is no longer shown. The
    // page just replaced stays until the next one, because the Bridge reads the clicked button's state after the click.
    private void Show(Control control)
    {
        replaced.ForEach(old => old.Dispose());
        replaced.Clear();
        replaced.AddRange(page.Controls.Cast<Control>());
        page.Controls.Clear();
        page.Controls.Add(control);
    }

    // The action is hidden behind a search, so repairing it takes the mouse and the keyboard.
    private Button SearchFor(Button action)
    {
        var search = new TextBox { Name = "ActionSearch", Width = 200 };
        search.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && string.Equals(search.Text.Trim(), action.Text, StringComparison.OrdinalIgnoreCase))
            {
                e.SuppressKeyPress = true;
                page.Controls.Add(action);
            }
        };
        return ButtonFor("Find an action", () =>
        {
            page.Controls.Add(search);
            _ = search.Focus();
        });
    }

    private static Button ButtonFor(string text, Action click)
    {
        var button = new Button { Name = text.Replace(" ", ""), Text = text, AutoSize = true };
        button.Click += (_, _) => click();
        return button;
    }
}
