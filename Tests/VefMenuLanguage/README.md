# Optional settings menu language

Run the fixture with the .NET 9 SDK from the repository root.

```sh
dotnet run --project Tests/VefMenuLanguage
```

To run the identical fixture against the original UAT file, provide its absolute path using the MSBuild property `SettingsRouteSource`.

```sh
git show 28897972895844a982899e5947fd648567548b44:Source/SettingsEntryRoute.cs > /tmp/SettingsEntryRoute.uat.cs
dotnet run --project Tests/VefMenuLanguage -p:SettingsRouteSource=/tmp/SettingsEntryRoute.uat.cs
```

The fixture compiles the complete settings route. It creates a minimal optional API with the expected assembly and method signature, records the registered Harmony postfix, then invokes that postfix for new menu lists. A deterministic translation stub makes the selected language visible in each half of the label. The UAT baseline fails the new-language check. Actual Harmony patching, translated resources and game UI rendering require the installed mods.
