<!--!
\file README_KO.md
\brief Dreamine.UI.Wpf.Controls - Dreamine UI 프레임워크의 커스텀 WPF 컨트롤 라이브러리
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
[![Docs](https://img.shields.io/badge/Docs-dreamine.kr-38BDF8)](https://dreamine.kr/libraries)
[![Guide](https://img.shields.io/badge/Guide-dreamine.kr-38BDF8)](https://dreamine.kr/guide)
[![Playground](https://img.shields.io/badge/Playground-dreamine.kr-7C3AED)](https://dreamine.kr/playground)
[![Book](https://img.shields.io/badge/%EB%8F%84%EC%84%9C-%EB%AC%B4%EB%84%88%EC%A7%80%EC%A7%80_%EC%95%8A%EB%8A%94_%EA%B5%AC%EC%A1%B0%EB%A5%BC_%EB%A7%8C%EB%93%9C%EB%8A%94_%EB%B2%95-black)](https://bookk.co.kr/bookStore/69c0f1b41461ec1ae849a0f6)

**Dreamine.UI.Wpf.Controls**는 Dreamine 기반 애플리케이션 전반에서 사용하는 핵심 커스텀 WPF 컨트롤 세트를 제공합니다.

상호작용 컨트롤, 네비게이션 인프라, 뷰 전환 유틸리티를 포함하며 모두 Dreamine MVVM 패턴과 통합되어 있습니다.

[➡️ 영어 문서 보기](./README.md)

---

## 1.1.0 설치 및 빠른 시작

이 브랜치의 대상은 net8.0-windows입니다. Windows 데스크톱 앱에서 WPF를 켜세요. Windows 전용 패키지입니다.

패키지 원본에서 아래 버전이 제공되는지 먼저 확인하세요. 공개 전에는 해당 버전을 포함한 로컬 피드를 사용합니다. 공개 버전은 상단 NuGet 배지에서 확인할 수 있습니다.

```sh
dotnet add package Dreamine.UI.Wpf.Controls --version 1.1.0
```

### 예제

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

### 업그레이드와 변경 사항

소유 화면이 최종 종료되면 정적 등록을 해제합니다. 원래 인스턴스를 전달하면 같은 키의 새 등록을 보호합니다. 재사용할 화면을 숨길 때는 화면 바인딩만 해제합니다.

기존 공개 멤버를 제거하지 않았습니다. 이전 버전에서 올릴 때 아래 사항을 확인하세요.

### 문제 해결

여러 기능에서 화면 이름이 겹치면 전체 타입 이름을 지정하세요. 팝업이 남으면 등록 키와 UI 디스패처를 확인하세요.

## 이 라이브러리가 해결하는 문제

Dreamine MVVM 기반 WPF 애플리케이션에는 다음이 필요합니다.

- 프로젝트별 기능이 추가된 표준 WPF 컨트롤의 스타일 확장
- 뷰 관리, 전역 입력 훅, 자동 로그아웃 타이머를 갖춘 네비게이션 바
- ViewModel 생명주기와 분리된 뷰 로딩을 위한 뷰 스위처
- Dreamine DI 컨테이너와 통합된 메시지 박스 및 체크 셀렉터 다이얼로그

---

## 주요 기능

- **DreamineButton** — 아이콘 + 그림자 + 등급 기반 접근 제어, 첨부 커맨드 지원
- **DreamineNavigationBar** — SharpHook 전역 키보드 훅과 유휴 로그아웃 타이머가 포함된 탭 기반 네비게이션 바
- **ViewLoader** — `DMContainer`를 통해 WPF 뷰와 ViewModel을 resolve하고 인스턴스화
- **ViewSwitcher** — 표시/숨김 전환 시 `IActivatable` / `IVisibilityAware` ViewModel에 알림
- **DreamineMessageBox** — 자동 닫힘 타이머가 있는 테마 적용 비동기 메시지 박스
- **DreamineCheckSelector** — 다중 항목 체크 리스트 셀렉터
- 스타일이 적용된 파생 컨트롤 전체: CheckBox, CheckLed, ComboBox, DataGrid, Expander, Image, Label, ListBox, PasswordBox, RadioButton, TabControl, TextBlock, TextBox, TimeSpinner

---

## 요구 사항

- **대상 프레임워크**: `net8.0-windows`
- **의존 패키지**:
  - `Dreamine.UI.Wpf`
  - `Dreamine.MVVM.ViewModels`
  - `Dreamine.MVVM.Interfaces`
  - `Microsoft.Xaml.Behaviors.Wpf`
  - `SharpHook` 5.3.8+

---

## 설치

### NuGet

```bash
dotnet add package Dreamine.UI.Wpf.Controls
```

### PackageReference

```xml
<PackageReference Include="Dreamine.UI.Wpf.Controls" />
```

---

## 프로젝트 구조

```text
Dreamine.UI.Wpf.Controls
├── CheckSelector/
│   └── DreamineCheckSelector.xaml(.cs)
├── Controls/
│   ├── DreamineButton.cs
│   ├── DreamineCheckBox.cs / DreamineCheckLed.cs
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

## 아키텍처 역할

```text
Dreamine.UI.Wpf
        │
Dreamine.UI.Wpf.Controls     ← 이 패키지
        │
Dreamine.UI.Wpf.Equipment
Dreamine.UI.Wpf.Themes
애플리케이션 코드
```

---

## 빠른 시작

### DreamineButton

```xml
xmlns:ctrl="clr-namespace:Dreamine.UI.Wpf.Controls;assembly=Dreamine.UI.Wpf.Controls"

<ctrl:DreamineButton Content="저장"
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
// 뷰 등록
ViewLoader.Register("MainView", typeof(MainView), typeof(MainViewModel));
```

### ViewSwitcher — ViewModel 생명주기

```csharp
// ViewModel에서 IActivatable 또는 IVisibilityAware 구현
public class DashboardViewModel : ViewModelBase, IActivatable
{
    public void Activate()   { /* 폴링 시작 */ }
    public void Deactivate() { /* 폴링 중지 */ }
}

// 시작 시 등록
ViewSwitcher.RegisterViewModel("DashboardView", dashboardVm);
```

### DreamineMessageBox

```csharp
var result = await DreamineMessageBox.ShowAsync(
    "변경 사항을 취소하시겠습니까?",
    "확인",
    autoClick: MessageBoxResult.Cancel,
    autoClickDelaySeconds: 10);
```

---

## 열거형 참조

| 열거형 | 값 | 사용처 |
|---|---|---|
| `SelectedVisualMode` | `BorderOnly`, `BackgroundOnly`, `Both` | `DreamineButton` |
| `IconPosition` | `Left`, `Right`, `Top`, `Bottom`, `Full` | `DreamineButton` |
| `ExpanderArrowPlacement` | `Left`, `Right` | `DreamineExpander` |
| `NavigationBarPosition` | `Left`, `Right`, `Top`, `Bottom` | `DreamineNavigationBar` |

---

## 설계 노트

- 모든 컨트롤은 생성 시 `Dreamine.UI.Wpf.Themes`에서 `ResourceDictionary`를 자동 병합
- `ViewSwitcher`는 로컬 딕셔너리를 사용 — 네비게이션 시작 전에 `RegisterViewModel`로 등록 필요
- `DreamineNavigationBar`는 프로세스 전체 키보드 모니터링에 `SharpHook.TaskPoolGlobalHook` 사용; 훅은 모든 인스턴스에서 공유
- Grade / MinimumGrade 접근 제어는 클릭 시점에 평가되며 로그인 시스템 불필요

---

## 라이선스

MIT License
