# .NET 10 Upgrade Plan

## Upgrade Options
- **Upgrade Strategy**: All-at-Once
- **Test Coverage**: Skip

### 01-framework-and-packages: Upgrade framework and package references

Retarget the single SDK-style ASP.NET Core project from net8.0 to net10.0 and align its EF Core, Swagger, and QR-code package references with the target framework. Preserve application behavior and remove only obsolete/unsupported package combinations.

**Done when**: GeziraClubDine.csproj targets net10.0 and uses supported .NET 10-compatible package versions.

### 02-build-and-runtime-validation: Validate build and runtime behavior

Restore and build the upgraded project, resolve .NET 10 compiler/API/package issues, and perform a startup smoke check. Address warnings in modified projects and verify the application starts without runtime configuration failures.

**Done when**: The project builds successfully with zero warnings/errors and starts successfully in the local environment.
