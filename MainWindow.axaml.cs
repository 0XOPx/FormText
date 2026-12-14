using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;

namespace FormText;

public sealed partial class MainWindow : Window
{
    private sealed class Document
    {
        public required TextBox Editor { get; init; }
        public required TabItem Tab { get; init; }
        public required TextBlock Header { get; init; }
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }
        public string SavedText { get; set; } = string.Empty;
        public string Name => FilePath is null ? "Untitled" : Path.GetFileName(FilePath);
    }

    private readonly Dictionary<TabItem, Document> documents = new();
    private bool dark = true;
    private bool allowClose;

    private Document? Current => EditorTabs.SelectedItem is TabItem tab && documents.TryGetValue(tab, out var document) ? document : null;

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, HandleShortcuts, RoutingStrategies.Tunnel);
        Closing += HandleClosing;
        ApplyTheme();
        NewDocument();
    }

    private void NewDocument()
    {
        var editor = CreateEditor();
        var header = new TextBlock { Text = "Untitled", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        var tab = new TabItem { Header = header, Content = editor };
        var document = new Document { Editor = editor, Tab = tab, Header = header };
        documents.Add(tab, document);
        EditorTabs.Items.Add(tab);
        EditorTabs.SelectedItem = tab;
        editor.TextChanged += (_, _) =>
        {
            document.IsDirty = !string.Equals(document.Editor.Text ?? string.Empty, document.SavedText, StringComparison.Ordinal);
            UpdateDocumentTitle(document);
            UpdateStatus();
        };
        editor.KeyUp += (_, _) => UpdateStatus();
        editor.PointerReleased += (_, _) => UpdateStatus();
        ApplyEditorTheme(editor);
        editor.Focus();
        UpdateStatus();
    }

    private TextBox CreateEditor()
    {
        return new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            IsUndoEnabled = true,
            UndoLimit = 1000,
            TextWrapping = WordWrapCheck.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 14,
            Padding = new Thickness(22, 18),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
            PlaceholderText = "Start typing...",
            IsInactiveSelectionHighlightEnabled = true
        };
    }

    private async void Open_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open files",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Text and source files")
                {
                    Patterns = ["*.txt", "*.md", "*.log", "*.ini", "*.cfg", "*.json", "*.xml", "*.csv", "*.cs", "*.cpp", "*.h", "*.py", "*.js", "*.html", "*.css"]
                },
                FilePickerFileTypes.All
            ]
        });

        foreach (var file in files)
        {
            var path = file.Path.LocalPath;
            var existing = documents.Values.FirstOrDefault(x => string.Equals(x.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                EditorTabs.SelectedItem = existing.Tab;
                continue;
            }

            try
            {
                var content = await File.ReadAllTextAsync(path, Encoding.UTF8);
                NewDocument();
                var document = Current!;
                document.Editor.Text = content;
                document.SavedText = content;
                document.FilePath = path;
                document.IsDirty = false;
                UpdateDocumentTitle(document);
            }
            catch (Exception exception)
            {
                await ShowMessageAsync("Unable to open file", exception.Message);
            }
        }
    }

    private async Task<bool> SaveDocumentAsync()
    {
        var document = Current;
        if (document is null)
            return false;

        if (document.FilePath is null)
            return await SaveDocumentAsAsync();

        return await SaveToPathAsync(document, document.FilePath);
    }

    private async Task<bool> SaveDocumentAsAsync()
    {
        var document = Current;
        if (document is null)
            return false;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save file",
            SuggestedFileName = document.FilePath is null ? "Untitled.txt" : Path.GetFileName(document.FilePath),
            DefaultExtension = "txt",
            FileTypeChoices =
            [
                new FilePickerFileType("Text files") { Patterns = ["*.txt"] },
                FilePickerFileTypes.All
            ]
        });

        if (file is null)
            return false;

        return await SaveToPathAsync(document, file.Path.LocalPath);
    }

    private async Task<bool> SaveToPathAsync(Document document, string path)
    {
        try
        {
            await File.WriteAllTextAsync(path, document.Editor.Text ?? string.Empty, new UTF8Encoding(false));
            document.FilePath = path;
            document.SavedText = document.Editor.Text ?? string.Empty;
            document.IsDirty = false;
            UpdateDocumentTitle(document);
            StatusText.Text = $"Saved {Path.GetFileName(path)}";
            return true;
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("Unable to save file", exception.Message);
            return false;
        }
    }

    private async Task<bool> ConfirmCloseAsync(Document document)
    {
        if (!document.IsDirty)
            return true;

        var previous = Current;
        EditorTabs.SelectedItem = document.Tab;
        var choice = await ShowChoiceAsync($"Save changes to {document.Name}?", "Save", "Discard", "Cancel");

        if (choice == 0)
        {
            var saved = await SaveDocumentAsync();
            if (previous is not null && documents.ContainsKey(previous.Tab))
                EditorTabs.SelectedItem = previous.Tab;
            return saved && !document.IsDirty;
        }

        if (previous is not null && documents.ContainsKey(previous.Tab))
            EditorTabs.SelectedItem = previous.Tab;

        return choice == 1;
    }

    private async void CloseTab_Click(object? sender, RoutedEventArgs e)
    {
        var document = Current;
        if (document is null || !await ConfirmCloseAsync(document))
            return;

        documents.Remove(document.Tab);
        EditorTabs.Items.Remove(document.Tab);

        if (EditorTabs.Items.Count == 0)
            NewDocument();

        UpdateStatus();
    }

    private async void HandleClosing(object? sender, WindowClosingEventArgs e)
    {
        if (allowClose)
            return;

        e.Cancel = true;

        foreach (var document in documents.Values.ToArray())
        {
            if (!await ConfirmCloseAsync(document))
                return;
        }

        allowClose = true;
        Close();
    }

    private void UpdateDocumentTitle(Document document)
    {
        document.Header.Text = document.Name + (document.IsDirty ? "  ●" : string.Empty);
        UpdateStatus();
    }

    private static readonly Dictionary<string, string> LanguageByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "C#",
        [".csx"] = "C# Script",
        [".c"] = "C",
        [".h"] = "C/C++ Header",
        [".cpp"] = "C++",
        [".cc"] = "C++",
        [".cxx"] = "C++",
        [".hpp"] = "C++ Header",
        [".hh"] = "C++ Header",
        [".hxx"] = "C++ Header",
        [".ixx"] = "C++ Module",
        [".rs"] = "Rust",
        [".py"] = "Python",
        [".pyw"] = "Python",
        [".js"] = "JavaScript",
        [".mjs"] = "JavaScript",
        [".cjs"] = "JavaScript",
        [".jsx"] = "JavaScript React",
        [".ts"] = "TypeScript",
        [".tsx"] = "TypeScript React",
        [".java"] = "Java",
        [".kt"] = "Kotlin",
        [".kts"] = "Kotlin Script",
        [".go"] = "Go",
        [".rb"] = "Ruby",
        [".php"] = "PHP",
        [".swift"] = "Swift",
        [".m"] = "Objective-C",
        [".mm"] = "Objective-C++",
        [".html"] = "HTML",
        [".htm"] = "HTML",
        [".css"] = "CSS",
        [".scss"] = "SCSS",
        [".sass"] = "Sass",
        [".less"] = "Less",
        [".xml"] = "XML",
        [".xaml"] = "XAML",
        [".axaml"] = "Avalonia XAML",
        [".json"] = "JSON",
        [".jsonc"] = "JSON with Comments",
        [".yaml"] = "YAML",
        [".yml"] = "YAML",
        [".toml"] = "TOML",
        [".ini"] = "INI",
        [".cfg"] = "Configuration",
        [".md"] = "Markdown",
        [".markdown"] = "Markdown",
        [".sql"] = "SQL",
        [".sh"] = "Shell",
        [".bash"] = "Bash",
        [".ps1"] = "PowerShell",
        [".psm1"] = "PowerShell",
        [".bat"] = "Batch",
        [".cmd"] = "Batch",
        [".lua"] = "Lua",
        [".pl"] = "Perl",
        [".r"] = "R",
        [".dart"] = "Dart",
        [".scala"] = "Scala",
        [".ex"] = "Elixir",
        [".exs"] = "Elixir",
        [".erl"] = "Erlang",
        [".hrl"] = "Erlang Header",
        [".hs"] = "Haskell",
        [".lhs"] = "Literate Haskell",
        [".fs"] = "F#",
        [".fsx"] = "F# Script",
        [".vb"] = "Visual Basic",
        [".vbs"] = "VBScript",
        [".vue"] = "Vue",
        [".svelte"] = "Svelte",
        [".astro"] = "Astro",
        [".graphql"] = "GraphQL",
        [".gql"] = "GraphQL",
        [".proto"] = "Protocol Buffers",
        [".dockerfile"] = "Dockerfile",
        [".make"] = "Makefile",
        [".mk"] = "Makefile",
        [".cmake"] = "CMake",
        [".gradle"] = "Gradle",
        [".groovy"] = "Groovy",
        [".asm"] = "Assembly",
        [".s"] = "Assembly",
        [".S"] = "Assembly",
        [".v"] = "Verilog",
        [".sv"] = "SystemVerilog",
        [".vhd"] = "VHDL",
        [".vhdl"] = "VHDL",
        [".tex"] = "LaTeX",
        [".bib"] = "BibTeX",
        [".csv"] = "CSV",
        [".tsv"] = "TSV",
        [".log"] = "Log"
    };

    private static string DetectLanguage(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "Plain text";

        var fileName = Path.GetFileName(filePath);

        if (fileName.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase))
            return "Dockerfile";

        if (fileName.Equals("Makefile", StringComparison.OrdinalIgnoreCase) || fileName.Equals("GNUmakefile", StringComparison.OrdinalIgnoreCase))
            return "Makefile";

        if (fileName.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase))
            return "CMake";

        if (fileName.Equals(".gitignore", StringComparison.OrdinalIgnoreCase) || fileName.Equals(".gitattributes", StringComparison.OrdinalIgnoreCase))
            return "Git Configuration";

        var extension = Path.GetExtension(filePath);
        return LanguageByExtension.TryGetValue(extension, out var language) ? language : "Plain text";
    }

    private void UpdateStatus()
    {
        var document = Current;
        if (document is null)
        {
            StatusText.Text = "No document";
            CaretText.Text = "Ln 1, Col 1";
            return;
        }

        var text = document.Editor.Text ?? string.Empty;
        var caret = Math.Clamp(document.Editor.CaretIndex, 0, text.Length);
        var line = 1;
        var lastLineBreak = -1;

        for (var i = 0; i < caret; i++)
        {
            if (text[i] == '\n')
            {
                line++;
                lastLineBreak = i;
            }
        }

        CaretText.Text = $"Ln {line}, Col {caret - lastLineBreak}";
        StatusText.Text = document.IsDirty ? "Modified" : "Ready";
        DocumentTypeText.Text = DetectLanguage(document.FilePath);
        Title = $"{document.Name}{(document.IsDirty ? " *" : string.Empty)} — FormText";
    }

    private void ApplyTheme()
    {
        RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        SetBrush("WindowBrush", dark ? "#17191F" : "#F4F5F8");
        SetBrush("SurfaceBrush", dark ? "#20232B" : "#FFFFFF");
        SetBrush("RaisedBrush", dark ? "#282C36" : "#ECEEF3");
        SetBrush("EditorBrush", dark ? "#17191F" : "#FAFBFD");
        SetBrush("ForegroundBrush", dark ? "#E8EAF0" : "#252936");
        SetBrush("MutedBrush", dark ? "#9299A8" : "#737B8C");
        SetBrush("BorderBrush", dark ? "#343946" : "#DDE1E9");
        SetBrush("AccentBrush", dark ? "#A5B0FF" : "#5267D8");
        SetBrush("AccentForegroundBrush", dark ? "#151827" : "#FFFFFF");
        ThemeButton.Content = dark ? "☼  Light theme" : "☾  Dark theme";

        foreach (var document in documents.Values)
            ApplyEditorTheme(document.Editor);
    }

    private void SetBrush(string key, string color)
    {
        Resources[key] = new SolidColorBrush(Color.Parse(color));
    }

    private void ApplyEditorTheme(TextBox editor)
    {
        editor.Foreground = (IBrush)Resources["ForegroundBrush"]!;
        editor.CaretBrush = (IBrush)Resources["AccentBrush"]!;
        editor.SelectionBrush = new SolidColorBrush(dark ? Color.Parse("#5267D8") : Color.Parse("#C8D1FF"));
        editor.SelectionForegroundBrush = Brushes.White;
    }

    private void Theme_Click(object? sender, RoutedEventArgs e)
    {
        dark = !dark;
        ApplyTheme();
    }

    private void WordWrap_Click(object? sender, RoutedEventArgs e)
    {
        WordWrapCheck.IsChecked = !(WordWrapCheck.IsChecked ?? true);
    }

    private void WordWrapChanged(object? sender, RoutedEventArgs e)
    {
        foreach (var document in documents.Values)
            document.Editor.TextWrapping = WordWrapCheck.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap;
    }

    private void Find_Click(object? sender, RoutedEventArgs e)
    {
        SearchPanel.IsVisible = true;
        ReplaceBox.IsVisible = false;
        FindBox.Focus();
        FindBox.SelectAll();
    }

    private void Replace_Click(object? sender, RoutedEventArgs e)
    {
        SearchPanel.IsVisible = true;
        ReplaceBox.IsVisible = true;
        FindBox.Focus();
        FindBox.SelectAll();
    }

    private void FindNext_Click(object? sender, RoutedEventArgs e)
    {
        var document = Current;
        var query = FindBox.Text ?? string.Empty;
        if (document is null || query.Length == 0)
        {
            StatusText.Text = "Enter text to find";
            return;
        }

        var editor = document.Editor;
        var source = editor.Text ?? string.Empty;
        var comparison = MatchCaseCheck.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var start = Math.Max(editor.SelectionEnd, editor.CaretIndex);
        var index = source.IndexOf(query, start, comparison);

        if (index < 0 && start > 0)
            index = source.IndexOf(query, 0, comparison);

        if (index < 0)
        {
            StatusText.Text = "No matches found";
            return;
        }

        editor.SelectionStart = index;
        editor.SelectionEnd = index + query.Length;
        editor.CaretIndex = index + query.Length;
        editor.Focus();
        StatusText.Text = "Match found";
        UpdateStatus();
    }

    private void ReplaceCurrent_Click(object? sender, RoutedEventArgs e)
    {
        var document = Current;
        var query = FindBox.Text ?? string.Empty;
        if (document is null || query.Length == 0)
            return;

        var comparison = MatchCaseCheck.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (string.Equals(document.Editor.SelectedText, query, comparison))
            document.Editor.SelectedText = ReplaceBox.Text ?? string.Empty;

        FindNext_Click(sender, e);
    }

    private void ReplaceAll_Click(object? sender, RoutedEventArgs e)
    {
        var document = Current;
        var query = FindBox.Text ?? string.Empty;
        if (document is null || query.Length == 0)
        {
            StatusText.Text = "Enter text to find";
            return;
        }

        var source = document.Editor.Text ?? string.Empty;
        var comparison = MatchCaseCheck.IsChecked == true ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var count = 0;
        var position = 0;

        while ((position = source.IndexOf(query, position, comparison)) >= 0)
        {
            count++;
            position += query.Length;
        }

        if (count == 0)
        {
            StatusText.Text = "No matches found";
            return;
        }

        document.Editor.Text = source.Replace(query, ReplaceBox.Text ?? string.Empty, comparison);
        StatusText.Text = $"Replaced {count} occurrence(s)";
        UpdateStatus();
    }

    private void Undo_Click(object? sender, RoutedEventArgs e)
    {
        Current?.Editor.Undo();
        UpdateStatus();
    }

    private void Redo_Click(object? sender, RoutedEventArgs e)
    {
        Current?.Editor.Redo();
        UpdateStatus();
    }

    private void Cut_Click(object? sender, RoutedEventArgs e) => Current?.Editor.Cut();
    private void Copy_Click(object? sender, RoutedEventArgs e) => Current?.Editor.Copy();
    private void Paste_Click(object? sender, RoutedEventArgs e) => Current?.Editor.Paste();
    private void SelectAll_Click(object? sender, RoutedEventArgs e) => Current?.Editor.SelectAll();

    private void New_Click(object? sender, RoutedEventArgs e) => NewDocument();

    private async void Save_Click(object? sender, RoutedEventArgs e) => await SaveDocumentAsync();

    private async void SaveAs_Click(object? sender, RoutedEventArgs e) => await SaveDocumentAsAsync();

    private async void Exit_Click(object? sender, RoutedEventArgs e)
    {
        Close();
        await Task.CompletedTask;
    }

    private void Tabs_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        UpdateStatus();
    }

    private void HandleShortcuts(object? sender, KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        if (e.Key == Key.N)
        {
            NewDocument();
            e.Handled = true;
        }
        else if (e.Key == Key.O)
        {
            Open_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            SaveAs_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.S)
        {
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.W)
        {
            CloseTab_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.F)
        {
            Find_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.H)
        {
            Replace_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private async Task<int> ShowChoiceAsync(string message, string first, string second, string third)
    {
        var dialog = new Window
        {
            Title = "FormText",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Background = (IBrush)Resources["SurfaceBrush"]!,
            Foreground = (IBrush)Resources["ForegroundBrush"]!,
            Padding = new Thickness(22)
        };

        var content = new StackPanel { Spacing = 18 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14 });
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8
        };
        var save = new Button { Content = first, MinWidth = 82 };
        var discard = new Button { Content = second, MinWidth = 82 };
        var cancel = new Button { Content = third, MinWidth = 82 };
        save.Click += (_, _) => dialog.Close(0);
        discard.Click += (_, _) => dialog.Close(1);
        cancel.Click += (_, _) => dialog.Close(2);
        buttons.Children.Add(save);
        buttons.Children.Add(discard);
        buttons.Children.Add(cancel);
        content.Children.Add(buttons);
        dialog.Content = content;
        return await dialog.ShowDialog<int>(this);
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Background = (IBrush)Resources["SurfaceBrush"]!,
            Foreground = (IBrush)Resources["ForegroundBrush"]!,
            Padding = new Thickness(22)
        };

        var content = new StackPanel { Spacing = 18 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        var button = new Button { Content = "OK", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, MinWidth = 80 };
        button.Click += (_, _) => dialog.Close();
        content.Children.Add(button);
        dialog.Content = content;
        await dialog.ShowDialog(this);
    }
}