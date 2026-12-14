using System.Drawing;

namespace FormText;

public sealed class FindReplaceForm : Form
{
    private readonly RichTextBox editor;
    private readonly bool dark;
    private readonly TextBox findBox = new();
    private readonly TextBox replaceBox = new();
    private readonly CheckBox matchCase = new() { Text = "Match case", AutoSize = true };
    private readonly Label resultLabel = new() { AutoSize = true };
    private readonly Color surface;
    private readonly Color foreground;

    public FindReplaceForm(RichTextBox editor, bool darkTheme, bool showReplace)
    {
        this.editor = editor;
        dark = darkTheme;
        surface = dark ? Color.FromArgb(45, 45, 48) : Color.FromArgb(245, 245, 245);
        foreground = dark ? Color.FromArgb(235, 235, 235) : Color.FromArgb(25, 25, 25);

        Text = showReplace ? "Replace" : "Find";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(430, showReplace ? 190 : 150);
        BackColor = surface;
        ForeColor = foreground;
        Font = new Font("Segoe UI", 9F);
        Padding = new Padding(12);

        var findLabel = new Label { Text = "Find:", Left = 14, Top = 18, Width = 90, ForeColor = foreground };
        findBox.SetBounds(105, 14, 305, 27);
        findBox.Text = editor.SelectedText;
        findBox.Font = new Font("Segoe UI", 9F);
        findBox.BorderStyle = BorderStyle.FixedSingle;

        Controls.Add(findLabel);
        Controls.Add(findBox);

        if (showReplace)
        {
            var replaceLabel = new Label { Text = "Replace with:", Left = 14, Top = 55, Width = 90, ForeColor = foreground };
            replaceBox.SetBounds(105, 51, 305, 27);
            replaceBox.Font = new Font("Segoe UI", 9F);
            replaceBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(replaceLabel);
            Controls.Add(replaceBox);
        }

        matchCase.SetBounds(105, showReplace ? 88 : 58, 120, 24);
        matchCase.ForeColor = foreground;
        Controls.Add(matchCase);

        var findNext = CreateButton("Find Next", 105, showReplace ? 120 : 90, 90, true);
        findNext.Click += (_, _) => FindNext();
        Controls.Add(findNext);

        if (showReplace)
        {
            var replace = CreateButton("Replace", 201, 120, 85);
            replace.Click += (_, _) => ReplaceCurrent();
            Controls.Add(replace);

            var replaceAll = CreateButton("Replace All", 292, 120, 95);
            replaceAll.Click += (_, _) => ReplaceEverything();
            Controls.Add(replaceAll);
        }

        resultLabel.SetBounds(105, showReplace ? 158 : 125, 300, 22);
        resultLabel.ForeColor = foreground;
        Controls.Add(resultLabel);

        AcceptButton = findNext;
        Shown += (_, _) =>
        {
            findBox.Focus();
            findBox.SelectAll();
        };
    }

    private Button CreateButton(string text, int left, int top, int width, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            Left = left,
            Top = top,
            Width = width,
            Height = 31,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Color.FromArgb(82, 139, 255) : surface,
            ForeColor = primary ? Color.White : foreground,
            Font = new Font("Segoe UI", 9F),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = primary ? Color.FromArgb(82, 139, 255) : dark ? Color.FromArgb(75, 75, 80) : Color.FromArgb(210, 214, 220);
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private StringComparison Comparison => matchCase.Checked ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private void FindNext()
    {
        var query = findBox.Text;
        if (query.Length == 0)
        {
            resultLabel.Text = "Enter text to find.";
            return;
        }

        var start = editor.SelectionStart + editor.SelectionLength;
        var index = editor.Text.IndexOf(query, start, Comparison);
        if (index < 0 && start > 0)
            index = editor.Text.IndexOf(query, 0, Comparison);

        if (index < 0)
        {
            resultLabel.Text = "No matches found.";
            return;
        }

        editor.Focus();
        editor.Select(index, query.Length);
        resultLabel.Text = "Match found.";
    }

    private void ReplaceCurrent()
    {
        if (findBox.Text.Length == 0)
            return;

        if (editor.SelectedText.Equals(findBox.Text, matchCase.Checked ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))
        {
            editor.SelectedText = replaceBox.Text;
            resultLabel.Text = "Replaced.";
        }

        FindNext();
    }

    private void ReplaceEverything()
    {
        var query = findBox.Text;
        if (query.Length == 0)
        {
            resultLabel.Text = "Enter text to find.";
            return;
        }

        var comparison = matchCase.Checked ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var source = editor.Text;
        var count = 0;
        var position = 0;
        var builder = new System.Text.StringBuilder();

        while (position < source.Length)
        {
            var index = source.IndexOf(query, position, comparison);
            if (index < 0)
            {
                builder.Append(source, position, source.Length - position);
                break;
            }

            builder.Append(source, position, index - position);
            builder.Append(replaceBox.Text);
            position = index + query.Length;
            count++;
        }

        if (source.Length == 0)
        {
            resultLabel.Text = "No matches found.";
            return;
        }

        editor.Text = builder.ToString();
        resultLabel.Text = $"Replaced {count} occurrence(s).";
    }
}
