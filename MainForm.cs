using System.Drawing;
using System.Text;

namespace FormText;

public sealed class MainForm : Form
{
    private sealed class Document
    {
        public required RichTextBox Editor { get; init; }
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }
        public string Name => FilePath is null ? "Untitled" : Path.GetFileName(FilePath);
    }

    private readonly TabControl tabs = new() { Dock = DockStyle.Fill, DrawMode = TabDrawMode.OwnerDrawFixed, ItemSize = new Size(132, 36), SizeMode = TabSizeMode.Fixed, Padding = new Point(18, 6) };
    private readonly ToolStrip toolbar = new() { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(10, 5, 10, 5), Height = 48, Font = new Font("Segoe UI", 9F) };
    private readonly StatusStrip status = new();
    private readonly ToolStripStatusLabel statusText = new("Ready");
    private readonly ToolStripStatusLabel caretText = new("Ln 1, Col 1");
    private readonly ToolStripMenuItem wrapItem = new("Word Wrap") { CheckOnClick = true, Checked = true };
    private readonly List<Document> documents = new();
    private bool dark = true;
    private bool loadingText;
    private Document? Current => tabs.SelectedTab?.Tag as Document;

    private Color Surface => dark ? Color.FromArgb(37, 37, 38) : Color.FromArgb(245, 245, 245);
    private Color EditorBackground => dark ? Color.FromArgb(30, 30, 30) : Color.White;
    private Color TextColor => dark ? Color.FromArgb(235, 235, 235) : Color.FromArgb(32, 36, 42);
    private Color Accent => Color.FromArgb(82, 139, 255);
    private Color MutedText => dark ? Color.FromArgb(155, 160, 170) : Color.FromArgb(105, 112, 122);

    public MainForm()
    {
        Text = "FormText";
        Font = new Font("Segoe UI", 9F);
        Icon = SystemIcons.Application;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(720, 480);
        Size = new Size(1100, 720);
        KeyPreview = true;

        var menu = CreateMenu();
        MainMenuStrip = menu;

        toolbar.Items.AddRange([
            MakeButton("New", NewDocument),
            MakeButton("Open", OpenDocument),
            MakeButton("Save", SaveDocument),
            new ToolStripSeparator(),
            MakeButton("Undo", () => Current?.Editor.Undo()),
            MakeButton("Redo", () => Current?.Editor.Redo()),
            new ToolStripSeparator(),
            MakeButton("Find", () => ShowFind(false)),
            MakeButton("Replace", () => ShowFind(true)),
            new ToolStripSeparator(),
            MakeButton("Dark", () => SetTheme(true)),
            MakeButton("Light", () => SetTheme(false))
        ]);

        status.SizingGrip = false;
        status.Font = new Font("Segoe UI", 8.5F);
        status.Padding = new Padding(10, 3, 10, 3);
        status.Items.Add(statusText);
        status.Items.Add(new ToolStripStatusLabel { Spring = true });
        status.Items.Add(caretText);

        Controls.Add(tabs);
        Controls.Add(toolbar);
        Controls.Add(status);
        Controls.Add(menu);

        tabs.SelectedIndexChanged += (_, _) => UpdateStatus();
        tabs.DrawItem += DrawTab;
        KeyDown += HandleShortcuts;
        FormClosing += HandleClosing;
        wrapItem.CheckedChanged += (_, _) =>
        {
            foreach (var document in documents)
                document.Editor.WordWrap = wrapItem.Checked;
        };

        ApplyTheme();
        NewDocument();
    }

    private MenuStrip CreateMenu()
    {
        var menu = new MenuStrip();

        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.Add(MakeMenuItem("New", NewDocument, Keys.Control | Keys.N));
        file.DropDownItems.Add(MakeMenuItem("Open...", OpenDocument, Keys.Control | Keys.O));
        file.DropDownItems.Add(MakeMenuItem("Save", SaveDocument, Keys.Control | Keys.S));
        file.DropDownItems.Add(MakeMenuItem("Save As...", SaveDocumentAs, Keys.Control | Keys.Shift | Keys.S));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(MakeMenuItem("Close Tab", CloseCurrentDocument, Keys.Control | Keys.W));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(MakeMenuItem("Exit", Close));

        var edit = new ToolStripMenuItem("&Edit");
        edit.DropDownItems.Add(MakeMenuItem("Undo", () => Current?.Editor.Undo(), Keys.Control | Keys.Z));
        edit.DropDownItems.Add(MakeMenuItem("Redo", () => Current?.Editor.Redo(), Keys.Control | Keys.Y));
        edit.DropDownItems.Add(new ToolStripSeparator());
        edit.DropDownItems.Add(MakeMenuItem("Cut", () => Current?.Editor.Cut(), Keys.Control | Keys.X));
        edit.DropDownItems.Add(MakeMenuItem("Copy", () => Current?.Editor.Copy(), Keys.Control | Keys.C));
        edit.DropDownItems.Add(MakeMenuItem("Paste", () => Current?.Editor.Paste(), Keys.Control | Keys.V));
        edit.DropDownItems.Add(MakeMenuItem("Select All", () => Current?.Editor.SelectAll(), Keys.Control | Keys.A));
        edit.DropDownItems.Add(new ToolStripSeparator());
        edit.DropDownItems.Add(MakeMenuItem("Find...", () => ShowFind(false), Keys.Control | Keys.F));
        edit.DropDownItems.Add(MakeMenuItem("Replace...", () => ShowFind(true), Keys.Control | Keys.H));

        var view = new ToolStripMenuItem("&View");
        view.DropDownItems.Add(wrapItem);
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(MakeMenuItem("Dark Theme", () => SetTheme(true)));
        view.DropDownItems.Add(MakeMenuItem("Light Theme", () => SetTheme(false)));

        menu.Items.AddRange([file, edit, view]);
        return menu;
    }

    private static ToolStripMenuItem MakeMenuItem(string text, Action action, Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(text)
        {
            ShortcutKeys = shortcut
        };
        item.Click += (_, _) => action();
        return item;
    }

    private static ToolStripButton MakeButton(string text, Action action)
    {
        var button = new ToolStripButton(text)
        {
            AutoSize = false,
            Size = new Size(76, 32),
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            Margin = new Padding(3, 0, 3, 0),
            TextAlign = ContentAlignment.MiddleCenter
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void DrawTab(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= tabs.TabPages.Count)
            return;

        var selected = e.Index == tabs.SelectedIndex;
        var bounds = e.Bounds;
        var background = selected ? EditorBackground : Surface;
        using var brush = new SolidBrush(background);
        e.Graphics.FillRectangle(brush, bounds);

        var page = tabs.TabPages[e.Index];
        var color = selected ? TextColor : MutedText;
        TextRenderer.DrawText(e.Graphics, page.Text, new Font("Segoe UI", 9F, selected ? FontStyle.Bold : FontStyle.Regular), bounds, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        if (selected)
        {
            using var accentBrush = new SolidBrush(Accent);
            e.Graphics.FillRectangle(accentBrush, bounds.Left + 18, bounds.Bottom - 3, bounds.Width - 36, 3);
        }
    }

    private void NewDocument()
    {
        var editor = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            AcceptsTab = true,
            DetectUrls = false,
            Font = new Font("Consolas", 11),
            WordWrap = wrapItem.Checked,
            HideSelection = false,
            ScrollBars = RichTextBoxScrollBars.Both
        };

        var document = new Document { Editor = editor };
        var page = new TabPage("Untitled") { Tag = document };
        page.Controls.Add(editor);
        documents.Add(document);
        tabs.TabPages.Add(page);
        tabs.SelectedTab = page;

        editor.TextChanged += (_, _) =>
        {
            if (loadingText)
                return;
            document.IsDirty = true;
            UpdateDocumentTitle(document);
            UpdateStatus();
        };
        editor.SelectionChanged += (_, _) => UpdateStatus();

        ApplyEditorTheme(editor);
        editor.Focus();
        UpdateStatus();
    }

    private void OpenDocument()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Open file",
            Filter = "Text and source files|*.txt;*.md;*.log;*.ini;*.cfg;*.json;*.xml;*.csv;*.cs;*.cpp;*.h;*.py;*.js;*.html;*.css|All files|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        foreach (var path in dialog.FileNames)
        {
            var alreadyOpen = documents.FirstOrDefault(d => string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (alreadyOpen is not null)
            {
                tabs.SelectedTab = GetPage(alreadyOpen);
                continue;
            }

            try
            {
                var content = File.ReadAllText(path, Encoding.UTF8);
                NewDocument();
                var document = Current!;
                loadingText = true;
                document.Editor.Text = content;
                loadingText = false;
                document.FilePath = path;
                document.IsDirty = false;
                UpdateDocumentTitle(document);
            }
            catch (Exception exception)
            {
                loadingText = false;
                MessageBox.Show(this, exception.Message, "Unable to open file", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void SaveDocument()
    {
        var document = Current;
        if (document is null)
            return;

        if (document.FilePath is null)
        {
            SaveDocumentAs();
            return;
        }

        SaveToPath(document, document.FilePath);
    }

    private void SaveDocumentAs()
    {
        var document = Current;
        if (document is null)
            return;

        using var dialog = new SaveFileDialog
        {
            Title = "Save file",
            Filter = "Text files|*.txt|All files|*.*",
            FileName = document.FilePath is null ? "Untitled.txt" : Path.GetFileName(document.FilePath),
            DefaultExt = "txt",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            SaveToPath(document, dialog.FileName);
    }

    private void SaveToPath(Document document, string path)
    {
        try
        {
            File.WriteAllText(path, document.Editor.Text, new UTF8Encoding(false));
            document.FilePath = path;
            document.IsDirty = false;
            UpdateDocumentTitle(document);
            statusText.Text = $"Saved {Path.GetFileName(path)}";
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Unable to save file", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CloseCurrentDocument()
    {
        var document = Current;
        if (document is null || !ConfirmClose(document))
            return;

        var page = GetPage(document);
        documents.Remove(document);
        tabs.TabPages.Remove(page);
        page.Dispose();

        if (tabs.TabPages.Count == 0)
            NewDocument();

        UpdateStatus();
    }

    private bool ConfirmClose(Document document)
    {
        if (!document.IsDirty)
            return true;

        var result = MessageBox.Show(this, $"Save changes to {document.Name}?", "FormText", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (result == DialogResult.Cancel)
            return false;
        if (result == DialogResult.No)
            return true;

        var previouslySelected = Current;
        tabs.SelectedTab = GetPage(document);
        SaveDocument();
        var saved = !document.IsDirty;

        if (previouslySelected is not null && documents.Contains(previouslySelected))
            tabs.SelectedTab = GetPage(previouslySelected);

        return saved;
    }

    private void HandleClosing(object? sender, FormClosingEventArgs e)
    {
        foreach (var document in documents.ToArray())
        {
            if (!ConfirmClose(document))
            {
                e.Cancel = true;
                return;
            }
        }
    }

    private TabPage GetPage(Document document)
    {
        return tabs.TabPages.Cast<TabPage>().First(page => ReferenceEquals(page.Tag, document));
    }

    private void UpdateDocumentTitle(Document document)
    {
        GetPage(document).Text = document.Name + (document.IsDirty ? " *" : "");
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var document = Current;
        if (document is null)
            return;

        var editor = document.Editor;
        var index = editor.SelectionStart;
        var line = editor.GetLineFromCharIndex(index) + 1;
        var lineStart = editor.GetFirstCharIndexOfCurrentLine();
        var column = index - Math.Max(0, lineStart) + 1;

        caretText.Text = $"Ln {line}, Col {column}";
        statusText.Text = document.IsDirty ? "Modified" : "Ready";
        Text = $"{document.Name}{(document.IsDirty ? " *" : "")} - FormText";
    }

    private void SetTheme(bool useDark)
    {
        dark = useDark;
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        BackColor = Surface;
        ForeColor = TextColor;
        tabs.BackColor = Surface;
        tabs.ForeColor = TextColor;
        toolbar.BackColor = Surface;
        toolbar.ForeColor = TextColor;
        var renderer = new ThemeRenderer(dark);
        toolbar.Renderer = renderer;
        toolbar.Padding = new Padding(10, 5, 10, 5);
        foreach (ToolStripItem item in toolbar.Items)
        {
            item.ForeColor = TextColor;
            if (item is ToolStripButton button)
            {
                button.BackColor = Surface;
                button.ForeColor = TextColor;
            }
        }
        status.BackColor = Surface;
        status.ForeColor = MutedText;
        statusText.ForeColor = MutedText;
        caretText.ForeColor = MutedText;
        MainMenuStrip!.Font = new Font("Segoe UI", 9F);
        MainMenuStrip.BackColor = Surface;
        MainMenuStrip.ForeColor = TextColor;
        MainMenuStrip.Renderer = renderer;

        foreach (ToolStripMenuItem item in MainMenuStrip!.Items)
        {
            item.BackColor = Surface;
            item.ForeColor = TextColor;
            item.DropDown.BackColor = Surface;
            item.DropDown.ForeColor = TextColor;
            item.DropDown.Renderer = renderer;
            foreach (ToolStripItem child in item.DropDownItems)
            {
                child.BackColor = Surface;
                child.ForeColor = TextColor;
            }
        }

        foreach (var document in documents)
            ApplyEditorTheme(document.Editor);
    }

    private void ApplyEditorTheme(RichTextBox editor)
    {
        editor.BackColor = EditorBackground;
        editor.ForeColor = TextColor;
        editor.Font = new Font("Consolas", 11F);
        editor.BorderStyle = BorderStyle.None;
    }

    private void ShowFind(bool replace)
    {
        if (Current is null)
            return;

        using var dialog = new FindReplaceForm(Current.Editor, dark, replace);
        dialog.ShowDialog(this);
    }

    private void HandleShortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.N)
        {
            NewDocument();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.O)
        {
            OpenDocument();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.S && e.Shift)
        {
            SaveDocumentAs();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.S)
        {
            SaveDocument();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.W)
        {
            CloseCurrentDocument();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.F)
        {
            ShowFind(false);
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.H)
        {
            ShowFind(true);
            e.SuppressKeyPress = true;
        }
    }

    private sealed class ThemeRenderer(bool useDark) : ToolStripProfessionalRenderer(new ThemeColorTable(useDark))
    {
        private readonly Color foreground = useDark ? Color.FromArgb(235, 235, 235) : Color.FromArgb(32, 36, 42);
        private readonly Color muted = useDark ? Color.FromArgb(155, 160, 170) : Color.FromArgb(105, 112, 122);
        private readonly Color surface = useDark ? Color.FromArgb(37, 37, 38) : Color.FromArgb(245, 245, 245);

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? foreground : muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(surface);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }
    }

    private sealed class ThemeColorTable(bool useDark) : ProfessionalColorTable
    {
        private Color Surface => useDark ? Color.FromArgb(37, 37, 38) : Color.FromArgb(245, 245, 245);
        private Color Dropdown => useDark ? Color.FromArgb(45, 45, 48) : Color.White;
        private Color Hover => useDark ? Color.FromArgb(62, 66, 74) : Color.FromArgb(225, 233, 245);
        private Color Border => useDark ? Color.FromArgb(65, 65, 65) : Color.FromArgb(210, 210, 210);

        public override Color ToolStripGradientBegin => Surface;
        public override Color ToolStripGradientMiddle => Surface;
        public override Color ToolStripGradientEnd => Surface;
        public override Color MenuStripGradientBegin => Surface;
        public override Color MenuStripGradientEnd => Surface;
        public override Color ToolStripDropDownBackground => Dropdown;
        public override Color ImageMarginGradientBegin => Dropdown;
        public override Color ImageMarginGradientMiddle => Dropdown;
        public override Color ImageMarginGradientEnd => Dropdown;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color MenuItemBorder => Border;
        public override Color MenuBorder => Border;
        public override Color ToolStripBorder => Border;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Surface;
        public override Color ButtonSelectedGradientBegin => Hover;
        public override Color ButtonSelectedGradientEnd => Hover;
        public override Color ButtonPressedGradientBegin => Hover;
        public override Color ButtonPressedGradientEnd => Hover;
    }
}
