# EF Core migrations

The initial schema is defined by the entity classes in `../Entities/` and the
model configuration in `../VirtualIntegratorDbContext.cs`.

The `20261214000000_Initial` migration was **hand-written** in this repo because
the dev workstation holding the original Circon install is Windows 7, which
cannot host the .NET 8 SDK (and therefore `dotnet ef`). Future migrations should
be generated via the normal tooling and will overwrite the model snapshot.

## First-time setup

1. Start Postgres:
   ```
   docker compose up -d postgres
   ```
2. From the repo root, install the EF Core tool if needed:
   ```
   dotnet tool install --global dotnet-ef --version 8.*
   ```
3. Apply the initial migration:
   ```
   dotnet ef database update --project src/VirtualIntegrator.Data
   ```

The design-time `DbContext` factory in `../DesignTimeDbContextFactory.cs` reads
the connection string from the `VI_DB_CONNECTION` environment variable, falling
back to `Host=localhost;...Password=vi` which matches `compose.yml`.

## Adding a migration

After changing entity classes:

```
dotnet ef migrations add <Name> --project src/VirtualIntegrator.Data
dotnet ef database update --project src/VirtualIntegrator.Data
```

Migrations and the model snapshot (`VirtualIntegratorDbContextModelSnapshot.cs`)
are committed alongside the entity changes that produced them.
