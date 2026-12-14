# FormText

FormText is a lightweight text editor built with C# and Avalonia UI.

## Requirements

- .NET 8 SDK
- Windows 10 or later, macOS, or Linux

## Build

Open a terminal in the project directory and run:

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

## Features

- Avalonia UI with a redesigned desktop interface
- Dark and Light themes
- Multiple document tabs
- New, Open, Save, and Save As
- Find and Replace, including Replace All
- Undo and Redo
- Cut, Copy, Paste, and Select All
- Word Wrap
- Line, column, and document type status
- Unsaved changes protection
- UTF-8 text file support

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+N | New document |
| Ctrl+O | Open |
| Ctrl+S | Save |
| Ctrl+Shift+S | Save As |
| Ctrl+W | Close tab |
| Ctrl+F | Find |
| Ctrl+H | Replace |
| Ctrl+Z | Undo |
| Ctrl+Y | Redo |

## UI framework

FormText uses Avalonia UI 12.2.1 and the Fluent theme.