# WiFi Switcher — AI Coding Agent Development Plan

## 1. Project Overview

Build a lightweight Windows desktop application for switching between existing saved WiFi profiles using a small, draggable, always-on-top floating widget.

The user can select WiFi profiles through a checklist and assign a unique number to each enabled profile. Selecting a number directly connects to the associated WiFi. A separate Switch button cycles through enabled profiles in numeric order.

An optional Auto Switch by Active Application feature connects to a configured eligible WiFi profile when a selected desktop application becomes the foreground window. Manual numbered switching and all existing settings remain available regardless of whether automation is enabled.

The application must run locally without a database, backend, or external services. Use existing Windows WiFi profiles and respect Windows and organizational network policies.

### Example

| Enabled | Number | WiFi profile | Display name |
| --- | --- | --- | --- |
| Yes | 1 | WiFi-A | Internet |
| Yes | 2 | WiFi-B | Development |
| No | — | WiFi-C | Hotspot |

- Click 1 to connect to WiFi-A.
- Click 2 to connect to WiFi-B.
- Click Switch to cycle between 1 and 2.
- WiFi-C is excluded until the user enables it in Settings.
- All profile mappings, names, and numbers are configurable, not hardcoded.

## 2. Technology Stack

| Component | Technology |
| --- | --- |
| Language | C# |
| Desktop UI | Windows Forms |
| Framework | .NET 8 (net8.0-windows) |
| Architecture | Layer-Based Architecture |
| WiFi integration | Windows Native WLAN API preferred; Netsh alternative |
| Configuration | Local JSON with System.Text.Json |
| Testing | Unit tests and Windows manual integration tests |
| Deployment | Windows x64 single-file self-contained executable |

Use one primary WinForms project and a separate test project. Avoid unnecessary libraries, Clean Architecture, microservices, a database, and web servers. Keep dependencies lightweight.

## 3. User Interface

### 3.1 Floating Widget

~~~text
┌─────────────────────────────────────────────┐
│ WiFi Switcher                       Pin  ⚙ │
│ Connected: WiFi-A                           │
│ [ 1: Internet ] [ 2: Development ] [Switch]  │
└─────────────────────────────────────────────┘
~~~

UI requirements:

- Compact, dark-themed widget with readable controls and status indicators.
- Always on Top, configurable using the pin control or Settings.
- Draggable by its header; save the last window position.
- Show the actual connected SSID or disconnected/unknown status.
- Generate numbered buttons dynamically from enabled profiles in numeric order.
- Highlight the verified active profile, not merely the last clicked button.
- Number and display label must be visible; full profile name or SSID may use a tooltip.
- If many networks are enabled, use a wrapping or expandable layout rather than clipping controls.
- Provide a Settings button and Switch button.
- Keep switching controls disabled while a connection request is in progress.
- Provide an accessible close or hide action.
- Do not steal focus each time the WiFi status is refreshed.
- Restore to a visible screen area after monitor/resolution changes.
- Use both text and color to convey connection state.

Status definitions:

| State | Visual |
| --- | --- |
| Connected | Green, confirmed active profile |
| Connecting | Amber, requested target |
| Disconnected / Unknown | Neutral |
| Failed | Red, actionable brief error |

### 3.2 Settings Form

~~~text
Manage WiFi profiles

Enabled   Number   Display name   Saved profile
[x]       [1]      Internet       WiFi-A
[x]       [2]      Development    WiFi-B
[ ]       [ ]      Hotspot        WiFi-C

[Refresh profiles]                     [Save]
~~~

Requirements:

- Read profiles already saved in Windows.
- Display a checkbox, number input, editable display label, and saved profile name.
- Allow the user to enable/disable each profile.
- Accept unique positive integer numbers for enabled profiles.
- Suggest the next available number when enabling a new profile.
- Allow numbers to be changed, and support gaps such as 1 and 3.
- Validate duplicate or invalid numbers before saving.
- Retain previous assignments for disabled profiles when possible.
- Refresh saved profiles without overwriting existing assignments.
- Show unavailable/removed profiles and exclude them from switching until available again.
- For systems with multiple wireless adapters, support choosing an adapter or associating a profile with an adapter.
- Keep the Windows profile identity separate from its display label and actual SSID.
- Include options for Always on Top, opacity, global hotkeys, and optional Windows startup.
- Update the floating widget immediately when settings are saved.

### 3.3 Number and Switch Behavior

- Direct selection: clicking number N connects to the enabled profile assigned to N.
- Cycle: choose the next eligible profile in numeric order, wrapping to the beginning.
- Example: enabled numbers 1, 2, and 3 cycle as 1 → 2 → 3 → 1.
- If number 2 is disabled, cycle as 1 → 3 → 1.
- If the active network is unassigned or disconnected, choose the first eligible profile.
- If the selected target is already connected, do nothing.
- If there are no eligible profiles, disable switching and prompt the user to open Settings.
- If a connection fails, report the failure and refresh actual connection state. Do not silently connect to another network.

### 3.4 Auto Switch by Active Application (Optional Phase 2B)

Add an Auto Switch toggle to the widget and an Application Rules section in Settings. Default: OFF.

Example:

| Enabled | Foreground application | Target WiFi |
| --- | --- | --- |
| Yes | SQL Server Management Studio | 2 — Development (WiFi-B) |
| Yes | Microsoft Edge | 1 — Internet (WiFi-A) |
| No | Visual Studio | — |

When an enabled rule matches the active desktop window, the app requests the mapped WiFi using the existing switching service. This refers to the foreground desktop application, not individual browser tabs, SSMS query tabs or document titles. See Section 15 for detailed implementation and safeguards.

### 3.5 Global Keyboard Shortcuts (Optional Phase 2)

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + 1 through 9 | Connect to corresponding enabled profile |
| Ctrl + Alt + W | Cycle to the next enabled profile |
| Ctrl + Alt + H | Show or hide widget |

Widget buttons may use numbers higher than 9; global numeric shortcuts initially support only 1–9. Make hotkeys optional, detect registration conflicts, and unregister hotkeys on exit.

## 4. Application Architecture

~~~mermaid
flowchart TD
    A[Floating Widget / Settings / System Tray] --> B[Application Services]
    B --> C[WiFi Service and Switching Coordinator]
    B --> D[Configuration Service]
    B --> E[Hotkey and Startup Services]
    B --> I[Optional Active Application Rule Engine]
    I --> C
    I --> J[Windows Foreground Window Monitor]
    C --> F[Windows WLAN Adapter]
    F --> G[Windows WiFi Profiles and Interfaces]
    D --> H[Local JSON Settings]
~~~

### Layer responsibilities

- Presentation: WinForms, widget, controls, user interactions, connection state display.
- Models: profile identity, network assignment, settings, connection state.
- Services: profile discovery, connection coordination, numeric selection, cycle logic, validation, settings, hotkeys.
- Infrastructure: Windows Native WLAN API or Netsh integration, filesystem operations.

UI forms must not directly execute WLAN commands. Use constructor injection and interfaces for testable logic. A DI container is optional.

## 5. Folder Structure

~~~text
WiFiSwitcher/
├── WiFiSwitcher.sln
├── src/
│   └── WiFiSwitcher/
│       ├── WiFiSwitcher.csproj
│       ├── Program.cs
│       ├── Forms/
│       │   ├── FloatingWidgetForm.cs
│       │   └── SettingsForm.cs
│       ├── Controls/
│       │   ├── NetworkButton.cs
│       │   └── ConnectionIndicator.cs
│       ├── Models/
│       │   ├── WiFiProfile.cs
│       │   ├── NetworkAssignment.cs
│       │   ├── ConnectionStatus.cs
│       │   ├── AppSettings.cs
│       │   └── ApplicationWiFiRule.cs            # Optional Phase 2B
│       ├── Interfaces/
│       │   ├── IWiFiService.cs
│       │   ├── IWiFiAdapter.cs
│       │   ├── IConfigurationService.cs
│       │   ├── IHotkeyService.cs
│       │   └── IForegroundApplicationMonitor.cs # Optional Phase 2B
│       ├── Services/
│       │   ├── WiFiService.cs
│       │   ├── SwitchingCoordinator.cs
│       │   ├── ConfigurationService.cs
│       │   ├── HotkeyService.cs
│       │   ├── StartupService.cs
│       │   ├── ApplicationRuleService.cs         # Optional Phase 2B
│       │   └── AutoSwitchCoordinator.cs          # Optional Phase 2B
│       ├── Infrastructure/
│       │   ├── NativeWifi/
│       │   │   ├── WlanApi.cs
│       │   │   └── NativeWiFiAdapter.cs
│       │   ├── Windows/
│       │   │   └── ForegroundWindowMonitor.cs   # Optional Phase 2B
│       │   └── ProcessExecutor.cs
│       ├── Helpers/
│       │   └── WindowHelper.cs
│       └── Assets/
│           └── app.ico
├── tests/
│   └── WiFiSwitcher.Tests/
└── README.md
~~~

Only create files required for the features being implemented. For example, ProcessExecutor is needed only if using Netsh. Avoid unused placeholders.

## 6. Data Models and Service Contracts

### WiFiProfile

- InterfaceId: Windows adapter identity.
- ProfileName: saved Windows profile name.
- Ssid: actual network name when known.

### NetworkAssignment

- InterfaceId: selected adapter identity.
- ProfileName: reference to existing Windows profile.
- DisplayName: editable widget label.
- Number: nullable when disabled.
- Enabled: whether the profile appears in the widget.

### ConnectionStatus

- InterfaceId.
- ActiveProfileName.
- ActiveSsid.
- State: Connected, Connecting, Disconnected, Unknown, Failed.
- RequestedProfileName: optional.
- ErrorMessage: optional.

### Example service contract

~~~csharp
public interface IWiFiService
{
    Task<IReadOnlyList<WiFiProfile>> GetProfilesAsync(
        CancellationToken cancellationToken);

    Task<ConnectionStatus> GetConnectionStatusAsync(
        CancellationToken cancellationToken);

    Task<ConnectionStatus> ConnectAsync(
        WiFiProfile profile,
        CancellationToken cancellationToken);
}
~~~

Adapt signatures as needed to identify the selected adapter explicitly. Keep network integration behind IWiFiAdapter to support testing with a fake implementation.

## 7. Configuration Storage

Store configuration per Windows user at:

~~~text
%LocalAppData%\WiFiSwitcher\settings.json
~~~

Example configuration (illustrative, not hardcoded defaults):

~~~json
{
  "schemaVersion": 1,
  "alwaysOnTop": true,
  "runOnStartup": false,
  "enableGlobalHotkeys": false,
  "widgetOpacity": 0.95,
  "refreshIntervalSeconds": 3,
  "widgetPosition": null,
  "selectedInterfaceId": null,
  "networks": [
    {
      "interfaceId": null,
      "number": 1,
      "profileName": "WiFi-A",
      "displayName": "Internet",
      "enabled": true
    },
    {
      "interfaceId": null,
      "number": 2,
      "profileName": "WiFi-B",
      "displayName": "Development",
      "enabled": true
    },
    {
      "interfaceId": null,
      "number": null,
      "profileName": "WiFi-C",
      "displayName": "Hotspot",
      "enabled": false
    }
  ],
  "autoSwitch": {
    "enabled": false,
    "focusDwellMilliseconds": 1500,
    "minSwitchIntervalSeconds": 10,
    "rules": []
  }
}
~~~

- Resolve an unspecified adapter only when unambiguous; otherwise ask the user to select one.
- Create default settings on the first run.
- Validate configuration on load and before saving.
- Save via a temporary file and atomic replacement where supported.
- Handle corrupt JSON gracefully. Preserve the invalid file for recovery.
- Persist settings and widget position between restarts.
- Never store WiFi passwords; use credentials already managed by Windows.

## 8. WiFi Integration

### Preferred: Windows Native WLAN API

Implement profile retrieval, interface enumeration, current connection query, and connection requests through a Windows WLAN adapter. Handle native resource cleanup, asynchronous completion, unsupported interfaces, permissions, disabled WiFi adapters, and unavailable WLAN service.

### Alternative: Netsh (MVP)

If Native WLAN API is impractical for the initial version, implement IWiFiAdapter using Windows commands:

~~~cmd
netsh wlan show profiles
netsh wlan show interfaces
netsh wlan connect name="WiFi-A" interface="Wi-Fi"
~~~

- Execute netsh.exe directly via ProcessStartInfo.
- Pass validated arguments without shell interpolation.
- Do not show a CMD window.
- Capture output, error output, and exit code.
- Use asynchronous execution and a bounded timeout.
- Account for localized Windows command output rather than assuming English labels universally.
- Confirm the actual connected profile after a connection request. A successful process exit alone does not prove connectivity.

Choose one approach for the MVP. Avoid shipping redundant implementations unless compatibility requires it.

### Switching Lifecycle

~~~mermaid
flowchart TD
    A[Click number or Switch] --> B[Resolve enabled profile]
    B --> C{Valid and available?}
    C -->|No| X[Show error]
    C -->|Yes| D{Already connected?}
    D -->|Yes| E[No action]
    D -->|No| F[Show Connecting]
    F --> G[Request connection]
    G --> H[Verify active profile with timeout]
    H --> I{Target confirmed?}
    I -->|Yes| J[Update widget to Connected]
    I -->|No| K[Report failure and refresh actual state]
~~~

Use a single switching coordinator to prevent overlapping connections. Implement cancellation-aware asynchronous operations, release switching locks on every outcome, and ensure form updates run on the WinForms UI thread. Prefer WLAN events for connection updates or poll at a configurable interval (default 3 seconds) without overlapping polls.

## 9. Functional Requirements and Priorities

| Requirement | Priority |
| --- | --- |
| Read existing saved WiFi profiles | P0 |
| Detect current active profile and SSID | P0 |
| Checklist and numeric mapping | P0 |
| Direct number click and cycle switching | P0 |
| Verified connection state and failure handling | P0 |
| Draggable Always on Top widget | P0 |
| Settings configuration persistence | P0 |
| System Tray integration | P1 |
| Global hotkeys | P1 |
| Optional auto-start Windows | P1 |
| Single application instance | P1 |
| Configurable opacity | P2 |
| Optional Auto Switch by foreground application | P2 |

P0 = MVP, P1 = Phase 2 enhancements, P2 = optional additions including application-based Auto Switch (Phase 2B).

## 10. Implementation Roadmap

### Phase 1 — MVP

#### Step 1: Initialize solution

- [x] Inspect existing repository and applicable project instructions.
- [x] Create WinForms .NET 8 solution and unit test project.
- [x] Create required models and service interfaces.
- [x] Establish minimal layer-based folder structure and dependency composition.

#### Step 2: WiFi integration

- [x] Retrieve saved Windows WiFi profiles and available adapters.
- [x] Retrieve active profile and SSID.
- [x] Implement asynchronous Connect with verified completion and timeout.
- [x] Implement direct numeric selection and ordered cycling.
- [x] Handle unavailable profiles, permission restrictions and disconnected adapters.
- [x] Prevent overlapping switch requests.

#### Step 3: Settings and configuration

- [x] Implement validated JSON storage.
- [x] Create saved profile checklist.
- [x] Implement editable, unique network numbers and labels.
- [x] Preserve user assignments during profile refresh.
- [x] Support adapter selection where needed.
- [x] Persist widget preferences and position.

#### Step 4: Floating widget

- [x] Build the compact dark-themed widget.
- [x] Render dynamic numbered buttons for enabled profiles.
- [x] Display verified connected, connecting, disconnected and failed states.
- [x] Implement Switch and Settings controls.
- [x] Implement draggable window and Always on Top.
- [x] Handle long labels, screen bounds and scaling.
- [x] Keep the UI responsive throughout connection attempts.

#### Step 5: MVP verification

- [x] Build solution and run unit tests.
- [ ] Execute Windows integration checks where authorized and available.
- [x] Inspect widget rendering and fix overlaps, clipping or unreadable controls.
- [x] Document setup, usage and limitations.

### Phase 2 — Windows Integration

- [x] Add system tray icon and Show/Hide, Settings, Exit actions.
- [x] Add configurable global keyboard shortcuts.
- [x] Handle hotkey conflicts and resource cleanup.
- [x] Add optional per-user auto-start, disabled by default.
- [x] Prevent multiple application instances.

### Phase 2B — Optional Application-Based Auto Switch

- [x] Add per-application rules and Auto Switch toggle (OFF by default).
- [x] Discover running applications/open windows and allow mapping to an enabled WiFi profile.
- [x] Monitor foreground application changes using Win32 APIs without reading window contents.
- [x] Implement stable-focus debounce, cooldown, duplicate suppression and latest-target coalescing.
- [x] Integrate automation with the same switching coordinator as manual actions.
- [x] Implement manual override/pause and explicit resume.
- [x] Persist rule configuration and invalidate rules targeting removed/disabled profiles.
- [x] Add unit tests, Windows UI tests, and read-only Win32 foreground smoke coverage for Section 15.
- [x] Verify existing manual behavior with automation OFF through automated regression tests.
- [ ] Execute real SSMS/Edge foreground and WiFi switching integration checks from Section 15.6.

### Phase 3 — Release

- [x] Run final build, tests, and Windows smoke test (Auto Switch OFF; no real network switching).
- [x] Publish single-file Windows x64 executable.
- [x] Verify executable launches on an appropriate Windows machine.
- [x] Deliver source code, README, tests, and executable.
- [x] Report any tests not executed and any known release limitations.

## 11. Testing and Acceptance Criteria

### Unit tests (no real network switching)

| Scenario | Expected behavior |
| --- | --- |
| Numbers 1, 2, 3 enabled | Cycle 1 → 2 → 3 → 1 |
| Number 2 disabled | Cycle 1 → 3 → 1 |
| Active profile not assigned | Choose first eligible number |
| Click number 3 | Request connection to mapped profile |
| Duplicate enabled numbers | Reject settings save |
| Negative or zero numbers | Reject settings save |
| Missing or disabled profile | Reject connection request |
| Target already connected | No redundant connection attempt |
| No enabled profiles | No switching; disable controls |
| Accepted request but wrong profile active | Do not show success |
| Timeout or failure | Show error and refresh actual state |
| Concurrent clicks | At most one in-flight switch |
| Multiple WiFi adapters | Connect using correct adapter and profile |
| Save/load configuration | Preserve numbers, labels, selection and preferences |
| Corrupt configuration | Recover gracefully and preserve invalid copy |

### Manual Windows integration checks

- [ ] Enumerate saved profiles on an authorized Windows machine.
- [ ] Enable two test profiles and set numbers 1 and 2.
- [ ] Switch both ways and confirm actual Windows active profile.
- [ ] Enable a third profile and confirm numeric order and wraparound.
- [ ] Disable a profile and verify it disappears from widget and cycle.
- [ ] Change network manually outside the widget and verify the display updates.
- [ ] Test disconnected adapter, out-of-range profile and failed connection.
- [ ] Verify Always on Top over ordinary windows and header dragging.
- [ ] Test long labels, display scaling and multiple monitors.
- [ ] Restart app and verify settings restore.
- [ ] If implemented, test tray, hotkeys, startup and proper exit.
- [ ] Ensure the UI stays responsive during a switch.
- [ ] Confirm no passwords or credentials are stored in app settings.

Only perform real WiFi switching on a machine and networks where authorized. If developing on a non-Windows or headless environment, do not claim Windows integration checks have passed. Record checks that remain unverified.

## 12. Build and Publish

From the repository root:

~~~powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet publish src/WiFiSwitcher/WiFiSwitcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none
~~~

Expected file: WiFiSwitcher.exe in the publish directory. Check actual output, including any additional native dependencies, and verify the executable on Windows before declaring the release ready.

## 13. Agent Development Rules

- Implement MVP before optional features.
- Keep the architecture lightweight, idiomatic, maintainable and testable.
- Do not hardcode user-specific SSIDs, profile names, or passwords.
- Do not add a database, backend, telemetry or external network calls.
- Keep network operations asynchronous with cancellation and bounded timeouts.
- Report actual verified connection state.
- Do not auto-retry indefinitely or switch to unrelated networks without user action.
- Do not run as administrator by default or bypass Windows execution policies or organizational network restrictions.
- Update implementation checklists based on actual work completed.
- Run applicable checks and report actual results after each phase.
- Do not claim features or Windows integration tests are complete if unverified.
- Respect existing repository workflow and ask before significant scope/architecture changes.

## 14. Definition of Done

The MVP is complete when the user can select saved WiFi profiles using checkboxes, assign unique numbers, connect to the corresponding profile by clicking a number, and cycle between enabled available profiles using an always-on-top floating widget.

The application must show verified actual connection status, remain responsive, and persist its settings across restarts. All applicable tests must pass, and any unverified Windows checks must be disclosed. The project must be publishable as a Windows executable.

### Assumptions and Limitations

- Windows already has saved credentials for the desired WiFi networks.
- The widget switches networks; it does not create simultaneous independent SSID connections on a single adapter.
- Switching can interrupt active database, API, VPN and internet connections.
- Always on Top applies to ordinary desktop windows, not necessarily secure desktop or exclusive full-screen applications.
- Windows device/network policies may restrict enumeration and switching.
- Global hotkeys, tray integration and auto-start are optional Phase 2 features.
- Application-based automation is opt-in and cannot determine whether SSMS has a running query or transaction; the user should pause it before important work.
- Auto Switch changes the WiFi connection for the entire computer, not just the foreground application.


## 15. Optional Feature — Auto Switch by Active Application

### 15.1 Goal and scope

Provide optional foreground-application-based WiFi switching while preserving all current functionality and settings. Example: SSMS is active → WiFi B (Development); Microsoft Edge is active → WiFi A (Internet). Users can add, edit, enable, disable, or remove mappings for other installed applications.

This is whole-device network switching, not per-process routing, simultaneous WiFi connections, or browser-tab monitoring. Do not use browser extensions, screen capture, window text scraping, keyboard logging, or application injection.

### 15.2 Settings and floating widget

~~~text
WiFi Switcher                         Pin  Gear
Connected: WiFi-A
[ 1: Internet ] [ 2: Development ] [Switch]
Auto Switch [ OFF / ON ]   [Pause / Resume]
Active app: Microsoft Edge (when enabled)
~~~

~~~text
Application Rules
Enable Auto Switch [ ]

Enabled   Application             WiFi target
[x]       SQL Server Management    [2: Development v]
[x]       Microsoft Edge           [1: Internet    v]
[ ]       Visual Studio            [Select WiFi    v]

[Add application] [Refresh running apps] [Save]
~~~

- Let users select an app from a list of running applications with visible top-level windows, or browse to its executable path.
- Label rules with a friendly app name and show executable identity for clarity.
- Select target from already enabled saved WiFi assignments, using their displayed number/label.
- Store the stable adapter/profile identity of the target, not the display number; renumbering a WiFi must not change which network an application rule selects.
- Provide an enabled checkbox per rule, unique application mapping, global Auto Switch ON/OFF, user-visible pause/resume, and safe defaults.
- The existing manual numbered buttons, Switch button, checklist, number assignment, always-on-top setting and keyboard features remain independent and fully functional.
- Show auto mode as Off, Monitoring, Connecting, Paused, or Error. Do not imply that a WiFi switch succeeded without verified connectivity.
- When disabled, stop monitoring and cancel pending automation; keep the current network and manual controls unchanged.

### 15.3 Windows foreground monitoring

Use Win32 foreground-window detection, such as GetForegroundWindow with GetWindowThreadProcessId, and an event-based foreground-change monitor (SetWinEventHook with EVENT_SYSTEM_FOREGROUND) or lightweight polling if events are impractical.

- Resolve the foreground HWND to the process and its executable identity; use normalized executable path when available.
- Common examples: ssms.exe and msedge.exe (verify actual process identities from the system, do not hardcode or rely solely on display titles).
- If executable path is unavailable due to permissions, gracefully mark the app unavailable or allow an explicitly selected process-name-only rule with a clear warning.
- Match only the active top-level user application. Do not trigger on background applications, minimized windows, Windows shell widgets, transient system dialogs or the WiFi widget/settings itself.
- Ignore unknown/unmapped apps and keep the current WiFi.
- Do not require administrator privileges by default; handle inaccessible processes without crashing.
- Dispose hooks/timers on disabling the feature and on exit. Marshal callbacks safely to the application thread.
- Read only the process identity necessary for rule matching. Do not access document contents, SQL queries, browser URLs or other sensitive application data.

### 15.4 Auto switch state machine and manual precedence

~~~mermaid
flowchart TD
    A[Foreground window changed] --> B{Auto enabled and not paused?}
    B -->|No| X[Keep current WiFi]
    B -->|Yes| C{Enabled application rule matches?}
    C -->|No| X
    C -->|Yes| D[Wait for stable foreground focus]
    D --> E{Target still valid, different and cooldown elapsed?}
    E -->|No| X
    E -->|Yes| F[Submit through existing switching coordinator]
    F --> G[Verify connectivity and update widget]
~~~

Rules:

1. Default global automation is OFF, with no predefined application mappings.
2. When enabled, evaluate the current foreground app and its user-defined rules.
3. Debounce focus changes for 1.5 seconds by default. Do not switch if focus changes before the dwell period ends.
4. Enforce a configurable 10-second minimum interval between automatic connection requests; keep only the latest desired target and revalidate current foreground focus after the cooldown.
5. Skip if target is already connected, disabled, unavailable or no longer eligible.
6. Both manual and automatic actions must use the same serialized switching coordinator.
7. Manual selection has priority. Clicking a numbered button or manual Switch while automation is on pauses automation immediately until the user explicitly resumes it. Pending automatic requests must be canceled/suppressed. If a native connection is already in flight, settle it before executing the latest manual request.
8. Pause and OFF never trigger another connection by themselves. Resume re-evaluates only the currently focused application.
9. After an automatic failure, show an error, refresh actual network state, and avoid retry loops. Require a fresh eligible focus change or explicit user action before retrying.
10. Removing or disabling a WiFi assignment invalidates dependent rules; notify users without silently remapping them to another profile.

### 15.5 Architecture additions

- IForegroundApplicationMonitor: monitor the currently focused application and expose changes.
- ForegroundWindowMonitor: Windows-specific Win32 implementation.
- ApplicationWiFiRule: rule identity, executable path or explicitly approved process name, friendly name, enabled state, target interface/profile.
- ApplicationRuleService: validate mappings, match foreground app, resolve valid targets.
- AutoSwitchCoordinator: manage enable/pause, debounce, cooldown, latest-target evaluation, and submission to existing SwitchingCoordinator.
- AppSettings: add backward-compatible autoSwitch settings. An older settings.json without this section must load with automation disabled and preserve all previous values.

Example of user-configured rules (illustrative names; populate actual executable identity and interface/profile from discovered system data):

~~~json
{
  "autoSwitch": {
    "enabled": true,
    "focusDwellMilliseconds": 1500,
    "minSwitchIntervalSeconds": 10,
    "rules": [
      {
        "enabled": true,
        "displayName": "SQL Server Management Studio",
        "matchType": "ProcessName",
        "processName": "ssms.exe",
        "targetInterfaceId": null,
        "targetProfileName": "WiFi-B"
      },
      {
        "enabled": true,
        "displayName": "Microsoft Edge",
        "matchType": "ProcessName",
        "processName": "msedge.exe",
        "targetInterfaceId": null,
        "targetProfileName": "WiFi-A"
      }
    ]
  }
}
~~~

Explicit process-name matching is shown for clarity; prefer user-selected full executable paths where available. Resolve null adapter identifiers only when unambiguous. Do not seed these sample rules or profiles into default settings.

### 15.6 Acceptance criteria and tests

| Scenario | Expected behavior |
| --- | --- |
| Auto mode OFF; focus SSMS or Edge | No automatic connection request; manual controls work |
| Auto mode ON; stable focus SSMS | Connect to configured Development WiFi if eligible |
| Auto mode ON; stable focus Edge | Connect to configured Internet WiFi if eligible |
| Switch tabs inside same application | No additional switch just because a tab changed |
| Foreground moves to unmapped application | Keep current WiFi |
| Widget or Settings receives focus | Do not trigger automation |
| Focus changes rapidly | Debounce and cooldown prevent repeated switches |
| Latest focus changes during cooldown | Only revalidated latest target may switch |
| Manual button clicked in Auto mode | Manual request takes priority; auto mode pauses |
| Target already connected | No redundant connection request |
| User resumes Auto mode | Re-evaluate current foreground mapping |
| Rule or profile disabled/removed | No automatic request to disabled/missing target |
| WiFi number is edited | Mapping still targets original saved adapter/profile |
| App identity cannot be read | No unsafe guess or unexpected switch |
| Existing settings lack autoSwitch section | Load successfully with automation disabled |
| Connection attempt fails | Show actual connection plus error; no retry flood |
| Auto mode disabled while monitoring | Release monitor and suppress pending auto actions |
| Focus changes while connecting | No concurrent switching; revalidate latest target |
| Manually switch WiFi with auto mode off | Existing MVP behavior unchanged |

Use fake monitors, clocks, and WiFi adapters for unit tests. Manual Windows testing should include real foreground switches between SSMS and Edge on authorized networks and confirm that network status is independently verified.

### 15.7 Important operational limitations

- Switching SSIDs interrupts or changes connectivity for all applications on the computer. An SSMS query, transaction, API request, VPN or download may be interrupted even when another application gains focus.
- Foreground detection does not know whether background applications are performing critical work. Warn users during initial opt-in and provide easy Pause/Resume.
- Automation must not evade organizational network restrictions or security policies. Only use saved WiFi networks and automation permitted by the user's IT administrator.
- Do not add browser extensions or application traffic routing for this feature.
