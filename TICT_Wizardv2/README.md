# TICT Wizard v2

TICT Wizard v2 is a Visual Studio extension for ethical reflection on software projects. It indexes the active solution and a local knowledge base, then uses Ollama to generate Dutch Socratic questions and answers in a Visual Studio tool window.

## Requirements

- Windows
- Visual Studio 2022/2026 with extension development support
- .NET 10 SDK
- SQL Server Express LocalDB
- Ollama at `http://localhost:11434`

Install and start the configured chat model:

```powershell
ollama pull granite4.2:3b
ollama serve
```

## Run the Extension

1. Open `TICT_Wizardv2.slnx` in Visual Studio.
2. Restore and build the solution.
3. Apply migrations in the Package Manager Console:

```powershell
Update-Database
```

4. Press <kbd>F5</kbd> to start an experimental Visual Studio instance.
5. Open a solution, then choose **View > Other Windows > TICT Chatbot**.

The default database is SQL Server LocalDB:

```text
Server=(localdb)\MSSQLLocalDB
Database=TICT_WizardV2
```

## Knowledge Base

Place `.txt`, `.json`, `.pdf`, `.docx`, or `.zip` files in:

```text
%USERPROFILE%\source\repos\TICT_Wizardv2\TICT_Wizardv2\MetaData\KB\Upload
```

Use the refresh button in the chatbot window to re-index the project and knowledge base.

## Database Migrations

Create a migration:

```powershell
Add-Migration MigrationName -OutputDir Data/Migrations
```

Apply migrations:

```powershell
Update-Database
```

## Troubleshooting

- Verify Ollama with `curl http://localhost:11434/api/tags`.
- Verify the chat model with `ollama pull granite4.2:3b`.
- Start LocalDB with `SqlLocalDB start MSSQLLocalDB`.
- Open a solution before starting the tool window or use the refresh button to trigger indexing.