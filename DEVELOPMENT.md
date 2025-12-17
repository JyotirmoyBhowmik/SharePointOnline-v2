# Enterprise SharePoint GRC Platform - Development Notes

## Development Environment Setup

### Prerequisites Installed
- ✅ Visual Studio 2022 or VS Code (recommended)
- ⏳ .NET 8 SDK (install from: https://dotnet.microsoft.com/download/dotnet/8.0)
- ⏳ PostgreSQL 16 (install from: https://www.enterprisedb.com/downloads)
- ✅ Git for version control

### First-Time Setup

1. **Clone and Open Solution**
   ```powershell
   cd "c:\Users\ZORO\SharePointOnline v2"
   # Open GRC.sln in Visual Studio or VS Code
   ```

2. **Install .NET SDK**
   - Download .NET 8 SDK x64 for Windows
   - Verify: `dotnet --version` should output 8.0.x

3. **Restore NuGet Packages**
   ```powershell
   dotnet restore
   ```

4. **Configure User Secrets (Development)**
   ```powershell
   cd src/GRC.Infrastructure
   dotnet user-secrets init
   dotnet user-secrets set "ConnectionStrings:GrcDatabase" "Host=localhost;Port=5432;Database=grc_dev;Username=postgres;Password=yourpassword"
   dotnet user-secrets set "AzureAd:TenantId" "your-tenant-id"
   dotnet user-secrets set "AzureAd:ClientId" "your-client-id"
   ```

## Project Structure Overview

```
src/
├── GRC.Core                    # Domain entities (no dependencies)
├── GRC.Infrastructure          # EF Core, Auth, Graph Client
├── Modules/
│   ├── GRC.Modules.Discovery   # Site scanning
│   ├── GRC.Modules.RBAC        # Permission management
│   ├── GRC.Modules.Audit       # Log ingestion
│   ├── GRC.Modules.Jobs        # Hangfire orchestration
│   ├── GRC.Modules.Advanced    # Version analytics, recycle bin
│   └── GRC.Modules.Reporting   # PDF/Excel generation
├── GRC.Web                     # ASP.NET Core web portal
└── GRC.WindowsService          # Background worker host

tests/
├── GRC.Core.Tests              # Unit tests
└── GRC.Integration.Tests       # Integration tests
```

## Database Development

### Entity Framework Migrations

```powershell
# Add new migration
cd src/GRC.Infrastructure
dotnet ef migrations add MigrationName

# Update database
dotnet ef database update

# Rollback to specific migration
dotnet ef database update PreviousMigrationName

# Generate SQL script
dotnet ef migrations script > migration.sql
```

### Working with ltree

```sql
-- Query descendants
SELECT * FROM inventory.DirectoryObjects 
WHERE Path <@ 'documents.folder1';

-- Query ancestors
SELECT * FROM inventory.DirectoryObjects 
WHERE Path @> 'documents.folder1.subfolder';

-- Get depth
SELECT nlevel(Path) FROM inventory.DirectoryObjects;
```

## Debugging Tips

### Debug Web Portal
```powershell
cd src/GRC.Web
dotnet run
# Access: https://localhost:5001
```

### Debug Windows Service Locally
```powershell
cd src/GRC.WindowsService
dotnet run
# Service runs in console mode for debugging
```

### Debug Hangfire Jobs
- Access Hangfire Dashboard: https://localhost:5001/hangfire
- Click on job to see stack traces
- Use "Requeue" to retry failed jobs

### Common Issues

**Issue**: EF Core can't find migrations  
**Fix**: Ensure you're in `GRC.Infrastructure` directory when running migrations

**Issue**: Graph API 401 Unauthorized  
**Fix**: Check certificate is installed and thumbprint matches appsettings.json

**Issue**: PostgreSQL connection refused  
**Fix**: Verify PostgreSQL service is running: `Get-Service postgresql-x64-16`

**Issue**: Hangfire jobs not executing  
**Fix**: Check Windows Service is running: `Get-Service SharePoint-GRC-Service`

## Testing

```powershell
# Run all tests
dotnet test

# Run with coverage
dotnet test /p:CollectCoverage=true

# Run specific category
dotnet test --filter "Category=Unit"
```

## Code Quality

### Linting
```powershell
# Format code
dotnet format

# Analyze code
dotnet build /p:EnforceCodeStyleInBuild=true
```

### Performance Profiling
- Use Visual Studio diagnostic Tools
- Monitor SQL queries via EF Core logging
- Check Hangfire Dashboard for job execution times

## Production Deployment Checklist

- [ ] Update `appsettings.Production.json` with production values
- [ ] Install certificate in Windows Certificate Store
- [ ] Change QuestPDF license to Enterprise
- [ ] Setup gMSA service account
- [ ] Configure firewall rules (Tier 1 → Tier 2 port 5432)
- [ ] Run `dotnet publish -c Release`
- [ ] Execute `deployment\install-service.ps1`
- [ ] Verify initial scan completes successfully
- [ ] Setup monitoring alerts

## Useful Commands

```powershell
# Build solution
dotnet build --configuration Release

# Publish Windows Service
dotnet publish src\GRC.WindowsService -c Release -o C:\GRC\bin

# Publish Web Portal
dotnet publish src\GRC.Web -c Release -o C:\inetpub\GRCPortal

# Check service status
Get-Service SharePoint-GRC-Service

# View service logs
Get-Content "C:\GRC\logs\service-*.txt" -Tail 50

# Trigger manual scan
Invoke-WebRequest -Uri "https://localhost:5001/api/discovery/scan" -Method POST
```

## Contributing Guidelines

1. Create feature branch: `git checkout -b feature/your-feature`
2. Write unit tests for new functionality
3. Update documentation
4. Run tests: `dotnet test`
5. Commit with descriptive message
6. Create pull request

## Support

For issues, check:
1. Application logs: `C:\GRC\logs\`
2. Windows Event Viewer: Application log
3. Hangfire Dashboard: Failed jobs section
4. PostgreSQL logs: `C:\Program Files\PostgreSQL\16\data\log\`
