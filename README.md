# WebApplication1

An ASP.NET Core MVC employee management application using Entity Framework Core, SQL Server, and ASP.NET Core Identity.

## Run locally

1. Install the .NET 10 SDK and configure `ConnectionStrings:DefaultConnection` for a SQL Server database.
2. Set a local admin password before the first run. In PowerShell:

   ```powershell
   $env:SeedAdminPassword = "use-a-unique-local-password"
   ```

3. Run the app from the repository root:

   ```powershell
   dotnet run --project .\WebApplication1\WebApplication1.csproj
   ```

The app seeds the `admin@crewbrew.local` administrator only when `SeedAdminPassword` is set. Do not commit passwords, connection credentials, or production data.
