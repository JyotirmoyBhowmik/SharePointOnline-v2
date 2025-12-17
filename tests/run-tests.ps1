# Run all tests
dotnet test

# Run with coverage
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover

# Run specific test class
dotnet test --filter "FullyQualifiedName~DirectoryObjectTests"

# Run with verbose output
dotnet test --logger "console;verbosity=detailed"
