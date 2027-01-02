using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Editor.Windows;

// The inspector's row under X and Y (05-126): its commands and how one is run. An object of its own for each showing, so
// that WPF takes the new one and the buttons ask again what they can do.
public sealed class TurnRow(IReadOnlyList<Command> commands, Action<Command> run)
{
    public IReadOnlyList<Command> Commands => commands;
    public void Run(Command command) => run(command);
    internal bool SameCommands(TurnRow next) => run == next.Runner && Commands.SequenceEqual(next.Commands);
    private Action<Command> Runner => run;

    // After an edit that renews the numbers alone: a square stretched into a bar can be turned
    public event Action? Changed;
    public void Refresh() => Changed?.Invoke();
}

// The three buttons side by side, as Figma's: a quarter turn and the two mirror images
public sealed class TurnButtons : UniformGrid
{
    private TurnRow? row;

    public TurnButtons()
    {
        Rows = 1;
        DataContextChanged += (_, e) =>
        {
            if (row is not null) row.Changed -= Show;
            row = e.NewValue as TurnRow;
            if (row is not null) row.Changed += Show;
            Show();
        };
    }

    private void Show()
    {
        if (row is null) return;
        for (int i = 0; i < row.Commands.Count; i++)
        {
            var command = row.Commands[i];
            if (i == Children.Count)
            {
                // By reference: the style and the icons are the window's, and the row has no window yet when it is filled
                var made = new Button();
                made.SetResourceReference(StyleProperty, "TurnButton");
                made.SetResourceReference(TagProperty, "Icon" + command.Id);
                int at = i;
                made.Click += (_, _) => row?.Run(row.Commands[at]);
                Children.Add(made);
            }
            var button = (Button)Children[i];
            bool can = command.Can;
            button.IsEnabled = can;
            Tip.Set(button, command.Text, command.Keys, can ? "" : $" · {Loc.T("LooksSame")}");
            AutomationProperties.SetName(button, command.Text);
        }
    }
}
