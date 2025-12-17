# Enterprise SharePoint GRC Platform

## Prerequisites

### Required Software
1. **.NET 8 SDK** - Download from: https://dotnet.microsoft.com/download/dotnet/8.0
   - Install the x64 Windows version
   - After installation, verify with: `dotnet --version`

2. **PostgreSQL 16** (Tier 2 Server)
   - Download EnterpriseDB installer: https://www.enterprisedb.com/downloads/postgres-postgresql-downloads
   - During installation, remember the postgres superuser password
   - Default port: 5432

3. **Visual Studio 2022** or **Visual Studio Code** (Optional but recommended)
   - Visual Studio 2022: https://visualstudio.microsoft.com/downloads/
   - VS Code: https://code.visualstudio.com/

### Azure AD Setup
1. Navigate to Azure Portal → Azure Active Directory → App registrations
2. Click "New registration"
   - Name: `SharePoint GRC Platform`
   - Supported account types: `Accounts in this organizational directory only`
3. Add API Permissions:
   - Microsoft Graph → Application permissions:
     - `Sites.Read.All` (or `Sites.Selected` for granular access)
     - `Directory.Read.All`
     - `AuditLog.Read.All`
     - `Mail.Send`
   - Click "Grant admin consent"
4. Create Certificate:
   ```powershell
   $cert = New-SelfSignedCertificate -Subject "CN=GRC-Platform" -CertStoreLocation "Cert:\CurrentUser\My" -KeyExportPolicy Exportable -KeySpec Signature -NotAfter (Get-Date).AddYears(2)
   $certPath = "C:\GRC\certs"
   New-Item -ItemType Directory -Force -Path $certPath
   Export-Certificate -Cert $cert -FilePath "$certPath\grc-cert.cer"
   Export-PfxCertificate -Cert $cert -FilePath "$certPath\grc-cert.pfx" -Password (ConvertTo-SecureString -String "YourStrongPassword" -Force -AsPlainText)
   ```
5. Upload `grc-cert.cer` to App Registration → Certificates & secrets

## Quick Start

### 1. Build the Solution
```powershell
cd "c:\Users\ZORO\SharePointOnline v2"
dotnet restore
dotnet build
```

### 2. Setup Database
```powershell
# Connect to PostgreSQL
psql -U postgres

# Run the setup script
\i deployment/setup-database.sql
```

### 3. Configure Application
Edit `src/GRC.Infrastructure/appsettings.json`:
- Update `ConnectionStrings:GrcDatabase` with your PostgreSQL connection
- Update `AzureAd:TenantId`, `AzureAd:ClientId`
- Set `AzureAd:CertificateThumbprint` from the certificate you created

### 4. Run Database Migrations
```powershell
cd src/GRC.Infrastructure
dotnet ef database update
```

### 5. Start the Application
```powershell
# Start Windows Service (Background Jobs)
cd src/GRC.WindowsService
dotnet run

# In a new terminal, start Web Portal
cd src/GRC.Web
dotnet run
```

Access the portal at: `https://localhost:5001`

## Project Structure

```
GRC/
├── src/
│   ├── GRC.Core/                    # Domain entities and interfaces
│   ├── GRC.Infrastructure/          # Cross-cutting services (Auth, DB, Logging)
│   ├── Modules/
│   │   ├── GRC.Modules.Discovery/   # Site and directory scanning
│   │   ├── GRC.Modules.RBAC/        # Permission management
│   │   ├── GRC.Modules.Audit/       # Audit log ingestion
│   │   ├── GRC.Modules.Jobs/        # Hangfire orchestration
│   │   ├── GRC.Modules.Advanced/    # Version analytics, recycle bin
│   │   └── GRC.Modules.Reporting/   # PDF and Excel reports
│   ├── GRC.Web/                     # ASP.NET Core web portal
│   └── GRC.WindowsService/          # Background service host
├── tests/
│   ├── GRC.Core.Tests/
│   ├── GRC.Integration.Tests/
│   └── TestDatabase/
├── deployment/
│   ├── setup-database.sql
│   ├── install-service.ps1
│   └── iis-config.ps1
└── docs/
    ├── architecture.md
    └── api-reference.md
```

## Architecture

**Modular Monolith Pattern**: Single deployment unit with logically separated modules

**Technology Stack**:
- Runtime: .NET 8 (LTS)
- Database: PostgreSQL 16 with ltree extension
- Job Scheduler: Hangfire
- SharePoint SDK: PnP Core SDK
- Reporting: QuestPDF, ClosedXML

**Key Features**:
1. **Discovery**: Automated tenant scanning with 3-level depth
2. **RBAC**: Permission flattening (expands nested groups)
3. **Audit**: Long-term log retention (7+ years)
4. **Analytics**: Version bloat detection and cleanup
5. **Compliance**: Retention labels, access reviews

## Development Roadmap

See [task.md](file:///.gemini/antigravity/brain/17776102-ece8-4a12-ba82-95cdbd63572c/task.md) for detailed task breakdown.

## License

Enterprise Internal Use Only
