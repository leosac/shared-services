# Leosac.SharedServices

Shared services for Leosac .NET applications, including application settings, persistent JSON configuration, software update checks and maintenance-plan management.

## Installation

```powershell
dotnet add package Leosac.SharedServices
```

Targets .NET 8 and .NET 10. Types are available in the `Leosac.SharedServices` namespace. Some device-identification features require Windows.

## Example

Read the latest software version for an application code:

```csharp
using Leosac.SharedServices;

using var httpClient = new HttpClient();
var updates = new AutoUpdate(httpClient);
await updates.CheckUpdate("your-application-code");
```

## Source and license

Source code and issue tracking: https://github.com/leosac/shared-services

Licensed under LGPL-3.0-only. See the source repository for license terms.
