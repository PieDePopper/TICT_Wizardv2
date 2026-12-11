# TICT Wizard v2

TICT Wizard v2 is a Visual Studio extension that provides an ethical reflection assistant for software projects. It indexes an open solution, combines relevant project fragments with a local knowledge base, and uses Ollama to generate Dutch Socratic questions and answers in a Visual Studio tool window.

## Features

- Opens a **TICT Chatbot** tool window from the Visual Studio **View > Other Windows** menu.
- Indexes source and configuration files in the active solution.
- Supports project files such as C#, XAML, JSON, XML, Markdown, YAML, Python, JavaScript, TypeScript, SQL, and more.
- Reads additional documents from the knowledge-base upload folder.
- Retrieves the most relevant project and knowledge-base fragments for each question.
- Uses a local Ollama model to produce ethical reflection questions and answers in Dutch.
- Stores projects, conversations, questions, answers, and knowledge-base metadata in SQL Server LocalDB.
- Generates an ethical opening prompt shortly after startup and refreshes it every 30 minutes.
- Re-indexes project and knowledge-base data on demand or daily around 02:00.

## Technology

- C# and .NET 10 (`net10.0-windows8.0`)
- Visual Studio Extensibility SDK
- WPF/XAML remote user control
- Entity Framework Core 10
- SQL Server Express LocalDB
- Ollama HTTP API
- FAISS native libraries for index storage
- DocumentFormat.OpenXml and PdfPig for DOCX and PDF text extraction

## Prerequisites

- Windows with Visual Studio 2022/2026 and Visual Studio extension development support
- .NET 10 SDK
- SQL Server Express LocalDB
- Ollama, available at `http://localhost:11434`
- The Ollama chat model used by the extension:

```powershell
ollama pull granite4.2:3b
ollama serve
```

## Getting Started

1. Clone the repository:

```powershell
git clone https://github.com/PieDePopper/TICT_Wizardv2.git
cd TICT_Wizardv2
```

2. Open `TICT_Wizardv2.slnx` in Visual Studio.

3. Restore packages and build the solution:

```powershell
dotnet restore
dotnet build
```

4. Apply the database migrations. In the Visual Studio Package Manager Console:

```powershell
Update-Database
```

The default connection string in `TICT_Wizardv2/appsettings.json` and `ChatToolWindow.cs` uses:

```text
(localdb)\MSSQLLocalDB
Database: TICT_WizardV2
```

5. Start Ollama and confirm that the chat model is installed:

```powershell
ollama run granite4.2:3b
```

6. Press <kbd>F5</kbd> to launch a Visual Studio experimental instance.

7. Open a solution in the experimental instance, then open the extension with:

**View > Other Windows > TICT Chatbot**

The extension indexes the active solution automatically. Use the refresh button in the tool window to re-index manually.

## Knowledge Base

Place supported knowledge-base documents in:

```text
%USERPROFILE%\source\repos\TICT_Wizardv2\TICT_Wizardv2\MetaData\KB\Upload
```

Supported document types include:

- `.txt`
- `.json`
- `.pdf`
- `.docx`
- `.zip`

ZIP archives are extracted before text is collected. Generated embeddings and metadata are written to:

```text
TICT_Wizardv2\MetaData\KB\Embedded
```

The knowledge base is re-indexed automatically around 02:00 and can be refreshed with the tool window refresh button.

## Project Structure

```text
TICT_Wizardv2/
  Commands/             Visual Studio command and tool window registration
  Data/                 EF Core context and database migrations
  Models/               Database entities and chat view model
  Services/AIService/   Ollama chat and relevant-fragment selection
  Services/ChatService/ Chat orchestration
  Services/EmbeddingService/
						File extraction, chunking, and FAISS index handling
  Services/ProjectService/
						Solution indexing and knowledge-base indexing
  Views/                Chat tool window and XAML interface
  Workers/              Background indexing and ethical prompt generation
  MetaData/             Generated project and knowledge-base indexes
```

## Database Migrations

Create a migration:

```powershell
Add-Migration MigrationName -OutputDir Data/Migrations
```

Apply migrations:

```powershell
Update-Database
```

The design-time connection string is read from `appsettings.json`.

## Troubleshooting

### Ollama is not reachable

Make sure Ollama is running and listening at `http://localhost:11434`:

```powershell
ollama serve
curl http://localhost:11434/api/tags
```

### The `granite4.2:3b` model is missing

Install it with:

```powershell
ollama pull granite4.2:3b
```

### LocalDB cannot be reached

Confirm that the SQL Server LocalDB instance exists:

```powershell
SqlLocalDB info
SqlLocalDB start MSSQLLocalDB
```

### No solution content is indexed

Open a solution in the Visual Studio experimental instance and use the refresh button. Generated project metadata is stored under:

```text
MetaData\Projects\<solution-name>
```

Directories such as `bin`, `obj`, `.git`, `.vs`, `node_modules`, `packages`, and `MetaData` are excluded from project indexing.

### FAISS native library errors

Build for `x64` and ensure the `win-x64` native runtime assets are preserved in the extension output. The extension currently exposes native support for x64 and ARM64 in the code, but the FAISS package must contain matching runtime assets.
