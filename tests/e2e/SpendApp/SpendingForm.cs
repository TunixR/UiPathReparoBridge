namespace SpendApp;

internal sealed class SpendingForm : Form
{
    private readonly bool changedUi;
    private readonly bool slow;
    private readonly FlowLayoutPanel page = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
    private readonly Label remainingBudget = new() { Name = "RemainingBudget", Text = "1000", Dock = DockStyle.Top };

    public SpendingForm(bool changedUi, bool slow, bool decision)
    {
        this.changedUi = changedUi;
        this.slow = slow;
        Text = "Spending requests";
        ClientSize = new Size(500, 300);
        Controls.Add(page);
        Controls.Add(remainingBudget);
        Show(decision ? DecisionForm() : ButtonFor("Open request 104", ShowRequest));
    }

    private static FlowLayoutPanel DecisionForm()
    {
        var form = new FlowLayoutPanel { Name = "Decision", FlowDirection = FlowDirection.TopDown, AutoSize = true };
        form.Controls.Add(new TextBox { Name = "Reason", Width = 200 });
        form.Controls.Add(new CheckBox { Name = "Urgent", Text = "Urgent", AutoSize = true });
        form.Controls.Add(new TextBox { Name = "Pin", Width = 100, UseSystemPasswordChar = true });
        return form;
    }

    private void ShowRequest()
    {
        var approve = ButtonFor("Approve", () => remainingBudget.Text = "700");
        if (slow)
        {
            ShowLater(approve);
        }
        else
        {
            Show(changedUi ? SearchFor(approve) : approve);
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

    private void Show(Control control)
    {
        page.Controls.Clear();
        page.Controls.Add(control);
    }

    // The changed UI hides the action behind a search, so repairing it takes the mouse and the keyboard.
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
