# ARKON Backend (ASP.NET Core + PostgreSQL)

## Requisitos
1. .NET 8 SDK (`dotnet --version`)
2. PostgreSQL 15+ (`psql`)

## Como configurar e executar
1. Crie o banco e aplique o schema:
   ```bash
   createdb arkon_mmorpg
   psql -d arkon_mmorpg -f schema.sql
   ```
2. Defina a variável de ambiente com a string de conexão (nunca coloque credenciais no Unity):
   ```powershell
   $env:ARKON_POSTGRES_CONN="Host=localhost;Port=5432;Database=arkon_mmorpg;Username=postgres;Password=SUA_SENHA"
   ```
3. Execute o backend:
   ```bash
   dotnet run
   ```
   O servidor responderá em `http://localhost:5080/api/health`.
