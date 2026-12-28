<!--!
\file README.md
\brief Dreamine.UI.Wpf.Controls - Custom WPF control library for the Dreamine UI framework.
\author Dreamine Core Team
\date 2026-06-12
\version 1.1.0
-->

# Dreamine.UI.Wpf.Controls

[![CI](https://github.com/CodeMaru-Dreamine/Dreamine.UI.Wpf.Controls/actions/workflows/ci.yml/badge.svg)](https://github.com/CodeMaru-Dreamine/Dreamine.UI.Wpf.Controls/actions/workflows/ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls)
[![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls&metric=security_rating)](https://sonarcloud.io/summary/new_code?id=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls&metric=coverage)](https://sonarcloud.io/summary/new_code?id=CodeMaru-Dreamine_Dreamine.UI.Wpf.Controls)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![.NET](https://img.shields.io/badge/.NET-8-512BD4)
![WPF](https://img.shields.io/badge/WPF-0078D7)
![Visual Studio](https://img.shields.io/badge/Visual%20Studio-2022%20%7C%202026-5C2D91)

[![NuGet](https://img.shields.io/nuget/v/Dreamine.UI.Wpf.Controls.svg)](https://www.nuget.org/packages/Dreamine.UI.Wpf.Controls)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Dreamine.UI.Wpf.Controls.svg)](https://www.nuget.org/packages/Dreamine.UI.Wpf.Controls)
[![Docs](https://img.shields.io/badge/Docs-dreamine.kr-38BDF8)](https://dreamine.kr/libraries?lang=en)
[![Guide](https://img.shields.io/badge/Guide-dreamine.kr-38BDF8)](https://dreamine.kr/guide?lang=en)
[![Playground](https://img.shields.io/badge/Playground-dreamine.kr-7C3AED)](https://dreamine.kr/playground?lang=en)
[![Book](https://img.shields.io/badge/Book-MVVM%20Architecture-black)](https://bookk.co.kr/bookStore/69c0f1b41461ec1ae849a0f6)

**Dreamine.UI.Wpf.Controls** provides the core set of custom WPF controls used across Dreamine-based applications.

It includes interactive controls, navigation infrastructure, and view-switching utilities — all integrated with the Dreamine MVVM pattern.

[➡️ 한국어 문서 보기](./README_KO.md)

---

## Install 1.1.0 and try it

This branch targets net8.0-windows. Enable WPF in a Windows desktop application. This package requires Windows.

Check that your configured source contains the version below. Before publication, use a local feed containing the build. The NuGet badge links to the published versions.

```sh
dotnet add package Dreamine.UI.Wpf.Controls --version 1.1.0
```

### Example

```csharp
using Dreamine.UI.Wpf.Controls.ViewRegion;

internal static class Screen
{
    internal static bool Release(object model)
    {
        ViewSwitcher.RegisterViewModel("Orders", model);
        return ViewSwitcher.UnregisterViewModel("Orders", model);
    }
}
```

```mermaid
flowchart LR
    Desktop --> Controls --> Core
    Controls --> WPF
```

### Upgrade and release notes

Release static registrations when their owner closes. Passing the original instance protects a newer registration using the same key. Hiding a reusable screen only disconnects its visual bindings.

No public member was removed. Check the following when migrating.

### Troubleshooting

Use qualified names for views in different features. When a popup stays open, check the exact registration key and the UI dispatcher.

## What this library solves

WPF applications built on Dreamine MVVM need:

- Styled controls that extend standard WPF controls with project-specific capabilities
- A navigation bar that manages views, global input hooks, and auto-logout timers
- A view-switcher that decouples view loading from ViewModel lifecycle
- Message box and check-selector dialogs that integrate with the Dreamine DI container

---

## Key Features

- **DreamineButton** — icon + shadow + grade-based access control, attached command support
- **DreamineNavigationBar** — tab-based navigation bar with SharpHook global keyboard hook and idle-logout timer
- **ViewLoader** — resolves and instantiates WPF views and ViewModels through `DMContainer`
- **ViewSwitcher** — notifies `IActivatable` / `IVisibilityAware` ViewModels on show/hide transitions
- **DreamineMessageBox** — themed async message box with auto-dismiss timer
- **DreamineCheckSelector** — multi-item check list selector
- Full suite of styled counterparts: CheckBox, CheckLed, ComboBox, DataGrid, Expander, Image, Label, ListBox, PasswordBox, RadioButton, TabControl, TextBlock, TextBox, TimeSpinner

---

## Requirements

- **Target Framework**: `net8.0-windows`
- **Dependencies**:
  - `Dreamine.UI.Wpf`
  - `Dreamine.MVVM.ViewModels`
  - `Dreamine.MVVM.Interfaces`
  - `Microsoft.Xaml.Behaviors.Wpf`
  - `SharpHook` 5.3.8+

---

## Installation

### NuGet

```bash
dotnet add package Dreamine.UI.Wpf.Controls
```

### PackageReference

```xml
<PackageReference Include="Dreamine.UI.Wpf.Controls" />
```

---

## Project Structure

```text
Dreamine.UI.Wpf.Controls
├── CheckSelector/
│   └── DreamineCheckSelector.xaml(.cs)
├── Controls/
│   ├── DreamineButton.cs
│   ├── DreamineCheckBox.cs
│   ├── DreamineCheckLed.cs
│   ├── DreamineComboBox.cs / DreamineControl.cs
│   ├── DreamineDataGrid.cs / DreamineExpander.cs
│   ├── DreamineImage.cs / DreamineLabel.cs
│   ├── DreamineListBox.cs / DreaminePasswordBox.cs
│   ├── DreamineRadioButton.cs / DreamineTabControl.cs
│   ├── DreamineTextBlock.cs / DreamineTextBox.cs
│   └── DreamineTimeSpinner.cs
├── MessageBox/
│   ├── DreamineMessageBox.cs
│   └── DreamineMessageBoxWindow.xaml(.cs)
└── Navigation/
    ├── ButtonData.cs
    ├── DreamineNavigationBar.xaml(.cs)
    ├── ViewLoader.cs
    └── ViewSwitcher.cs
```

---

## Architecture Role

```text
Dreamine.UI.Wpf
        │
Dreamine.UI.Wpf.Controls     ← this package
        │
Dreamine.UI.Wpf.Equipment
Dreamine.UI.Wpf.Themes
Application Code
```

---

## Quick Start

### DreamineButton

```xml
xmlns:ctrl="clr-namespace:Dreamine.UI.Wpf.Controls;assembly=Dreamine.UI.Wpf.Controls"

<ctrl:DreamineButton Content="Save"
                     Command="{Binding SaveCommand}"
                     Grade="1"
                     MinimumGrade="1"
                     UseShadow="True" />
```

### DreamineNavigationBar

```xml
<ctrl:DreamineNavigationBar ButtonDatas="{Binding MenuItems}"
                             AutoLogoutSeconds="300" />
```

```csharp
// Register views for navigation
ViewLoader.Register("MainView", typeof(MainView), typeof(MainViewModel));
```

### ViewSwitcher — ViewModel lifecycle

```csharp
// In your ViewModel, implement IActivatable or IVisibilityAware
public class DashboardViewModel : ViewModelBase, IActivatable
{
    public void Activate()   { /* start polling */ }
    public void Deactivate() { /* stop polling  */ }
}

// Register at startup
ViewSwitcher.RegisterViewModel("DashboardView", dashboardVm);
```

### DreamineMessageBox

```csharp
var result = await DreamineMessageBox.ShowAsync(
    "Discard changes?",
    "Confirm",
    autoClick: MessageBoxResult.Cancel,
    autoClickDelaySeconds: 10);
```

---

## Enum Reference

| Enum | Values | Used By |
|---|---|---|
| `SelectedVisualMode` | `BorderOnly`, `BackgroundOnly`, `Both` | `DreamineButton` |
| `IconPosition` | `Left`, `Right`, `Top`, `Bottom`, `Full` | `DreamineButton` |
| `ExpanderArrowPlacement` | `Left`, `Right` | `DreamineExpander` |
| `NavigationBarPosition` | `Left`, `Right`, `Top`, `Bottom` | `DreamineNavigationBar` |

---

## Design Notes

- All controls auto-merge their `ResourceDictionary` from `Dreamine.UI.Wpf.Themes` at construction time
- `ViewSwitcher` uses a local dictionary — ViewModels must be registered via `RegisterViewModel` before navigation begins
- `DreamineNavigationBar` uses `SharpHook.TaskPoolGlobalHook` for process-wide keyboard monitoring; the hook is shared across all instances
- Grade / MinimumGrade access control is evaluated at click time; no login system is required

---

## License

MIT License
