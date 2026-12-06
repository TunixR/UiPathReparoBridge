namespace SpendApp;

internal sealed class SpendingForm : Form
{
    private readonly bool changedUi;
    private readonly FlowLayoutPanel page = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
    private readonly Label remainingBudget = new() { Name = "RemainingBudget", Text = "1000", Dock = DockStyle.Top };

    public SpendingForm(bool changedUi)
    {
        this.changedUi = changedUi;
        Text = "Spending requests";
        ClientSize = new Size(500, 300);
        Controls.Add(page);
        Controls.Add(remainingBudget);
        Show(ButtonFor("Open request 104", ShowRequest));
    }

    private void ShowRequest()
    {
        var approve = ButtonFor("Approve", () => remainingBudget.Text = "700");
        Show(changedUi ? SearchFor(approve) : approve);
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
