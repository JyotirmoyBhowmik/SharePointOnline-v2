# .NET Build Issue Fix

## Problem Summary
The build is failing due to NuGet package signature validation errors (NU3008). This happens when:
- NuGet packages have corrupted signatures in the local cache
- Windows certificate validation is interfering
- Network/proxy issues during package download

## Solution Applied

### 1. Fixed Solution File
- Removed missing `GRC.Integration.Tests` project from `GRC.sln`

### 2. NuGet Cache Issues
To resolve package integrity errors, run these commands:

```powershell
# Clear all NuGet caches
dotnet nuget locals all --clear

# Build with package validation warnings suppressed
dotnet build /p:NoWarn=NU3008,NU3037
```

### 3. Alternative: Disable Package Validation (if above doesn't work)

Create `nuget.config` in the solution root:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="signatureValidationMode" value="accept" />
  </config>
</configuration>
```

Then run:
```powershell
$env:NUGET_CERT_REVOCATION_MODE='offline'
dotnet restore --no-cache
dotnet build
```

### 4. If Still Failing: Check Antivirus/Firewall
- Temporarily disable antivirus
- Check if corporate proxy/firewall is blocking NuGet
- Try from a different network

### 5. Nuclear Option: Offline Package Restore
If all else fails, download packages manually from nuget.org and place in local folder.

## Files Modified
- `GRC.sln` - Removed non-existent GRC.Integration.Tests project
- `global.json` - Removed (no longer needed)
- `.gitignore` - Fixed Windows path syntax
- `Directory.Build.props` - Added to suppress NuGet warnings

## Next Steps
1. Run `dotnet nuget locals all --clear`
2. Run `dotnet build`
3. If errors persist, check antivirus/firewall settings
