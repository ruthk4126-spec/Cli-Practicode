using System.CommandLine;

// ==== 1. מילון השפות ====
Dictionary<string, string[]> LanguageExtensions = new(StringComparer.OrdinalIgnoreCase)
{
    ["cs"] = new[] { ".cs" },
    ["csharp"] = new[] { ".cs" },
    ["js"] = new[] { ".js", ".jsx", ".mjs", ".cjs" },
    ["javascript"] = new[] { ".js", ".jsx", ".mjs", ".cjs" },
    ["ts"] = new[] { ".ts", ".tsx" },
    ["typescript"] = new[] { ".ts", ".tsx" },
    ["py"] = new[] { ".py" },
    ["python"] = new[] { ".py" },
    ["java"] = new[] { ".java" },
    ["c"] = new[] { ".c", ".h" },
    ["cpp"] = new[] { ".cpp", ".cc", ".hpp", ".hh" },
    ["go"] = new[] { ".go" },
    ["rs"] = new[] { ".rs" },
    ["php"] = new[] { ".php" },
    ["rb"] = new[] { ".rb" },
    ["html"] = new[] { ".html", ".htm" },
    ["css"] = new[] { ".css" },
    ["sql"] = new[] { ".sql" },
    ["sh"] = new[] { ".sh" },
};

// ==== 2. הגדרת האפשרויות ====
var outputOption = new Option<string>(
    new[] { "--output", "-o" },
    "File path and name (full path or just a file name)");

var languageOption = new Option<string>(
    new[] { "--language", "-l" },
    "Comma-separated list of languages (e.g. cs,js) or 'all'")
{
    IsRequired = true
};

var noteOption = new Option<bool>(
    new[] { "--note", "-n" },
    "Write the source file path as a comment before each file");

var sortOption = new Option<string>(
    new[] { "--sort", "-s" },
    "Sort order: 'alpha' (file name) or 'type' (file extension). Default: alpha")
{
    ArgumentHelpName = "alpha|type"
};
sortOption.SetDefaultValue("alpha");

var removeEmptyLinesOption = new Option<bool>(
    new[] { "--remove-empty-lines", "-r" },
    "Remove empty lines from the source code");

var authorOption = new Option<string>(
    new[] { "--author", "-a" },
    "Name of the author to write at the top of the bundle");

// ==== 3. פקודת bundle ====
var bundleCommand = new Command("bundle", "Bundle code files to a single file");
bundleCommand.AddOption(outputOption);
bundleCommand.AddOption(languageOption);
bundleCommand.AddOption(noteOption);
bundleCommand.AddOption(sortOption);
bundleCommand.AddOption(removeEmptyLinesOption);
bundleCommand.AddOption(authorOption);

bundleCommand.SetHandler((output, language, note, sort, removeEmptyLines, author) =>
{
    // ולידציה: פלט
    if (string.IsNullOrWhiteSpace(output))
    {
        Console.WriteLine("Error: --output is required (file name or full path).");
        Environment.ExitCode = 1;
        return;
    }

    // ולידציה: שפה
    var extensions = ResolveExtensions(language, out var langError);
    if (extensions is null)
    {
        Console.WriteLine("Error: " + langError);
        Environment.ExitCode = 1;
        return;
    }

    // ולידציה: מיון
    var sortMode = sort?.Trim().ToLowerInvariant();
    if (sortMode != "alpha" && sortMode != "type")
    {
        Console.WriteLine("Error: --sort must be either 'alpha' or 'type'.");
        Environment.ExitCode = 1;
        return;
    }

    // ולידציה: נתיב הפלט (תמיכה בשם קובץ בלבד)
    string outputPath;
    try
    {
        outputPath = Path.GetFullPath(output);
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error: invalid output path. " + ex.Message);
        Environment.ExitCode = 1;
        return;
    }

    var outDirectory = Path.GetDirectoryName(outputPath);
    if (string.IsNullOrWhiteSpace(outDirectory) || !Directory.Exists(outDirectory))
    {
        Console.WriteLine($"Error: the output directory does not exist: {outDirectory}");
        Environment.ExitCode = 1;
        return;
    }

    // איסוף הקבצים
    var sourceDir = Directory.GetCurrentDirectory();
    var files = CollectFiles(sourceDir, extensions);

    if (files.Count == 0)
    {
        Console.WriteLine("Error: no matching code files were found.");
        Environment.ExitCode = 1;
        return;
    }

    // מיון
    if (sortMode == "alpha")
        files = files.OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList();
    else
        files = files.OrderBy(f => Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)
                     .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList();

    // כתיבה
    try
    {
        using (var writer = new StreamWriter(outputPath, false))
        {
            if (!string.IsNullOrWhiteSpace(author))
            {
                writer.WriteLine($"// Author: {author}");
                writer.WriteLine();
            }

            foreach (var file in files)
            {
                if (note)
                {
                    var relative = Path.GetRelativePath(sourceDir, file);
                    writer.WriteLine($"// Source: {relative}");
                }

                var content = File.ReadAllText(file);
                if (removeEmptyLines)
                {
                    var lines = content
                        .Split('\n')
                        .Select(l => l.TrimEnd('\r'))
                        .Where(l => !string.IsNullOrWhiteSpace(l));
                    writer.WriteLine(string.Join(Environment.NewLine, lines));
                }
                else
                {
                    writer.Write(content);
                }

                writer.WriteLine();
                writer.WriteLine();
            }
        }

        Console.WriteLine($"File was created with {files.Count} files.");
    }
    catch (UnauthorizedAccessException)
    {
        Console.WriteLine("Error: no permission to write to that location");
        Environment.ExitCode = 1;
    }
    catch (IOException ex)
    {
        Console.WriteLine("Error: " + ex.Message);
        Environment.ExitCode = 1;
    }
}, outputOption, languageOption, noteOption, sortOption, removeEmptyLinesOption, authorOption);

// ==== 4. פקודת create-rsp ====
var createRspCommand = new Command("create-rsp", "Create a response file (.rsp) with a ready bundle command");
createRspCommand.SetHandler(() =>
{
    // ---- output ----
    Console.WriteLine("Enter output file path (file name or full path):");
    var output = Console.ReadLine()?.Trim() ?? "";
    if (string.IsNullOrWhiteSpace(output))
    {
        Console.WriteLine("Error: output file path is required.");
        Environment.ExitCode = 1;
        return;
    }

    // ---- language ----
    Console.WriteLine("Enter languages (e.g. cs,js or all):");
    var language = Console.ReadLine()?.Trim() ?? "";
    if (ResolveExtensions(language, out var err) is null)
    {
        Console.WriteLine("Error: " + err);
        Environment.ExitCode = 1;
        return;
    }

    // ---- note ----
    Console.WriteLine("Include source notes? (y/n):");
    var note = Console.ReadLine()?.Trim().ToLowerInvariant() == "y";

    // ---- sort ----
    Console.WriteLine("Sort by: alpha / type (default alpha):");
    var sort = Console.ReadLine()?.Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(sort))
        sort = "alpha";
    else if (sort != "alpha" && sort != "type")
    {
        Console.WriteLine("Error: sort must be either 'alpha' or 'type'.");
        Environment.ExitCode = 1;
        return;
    }

    // ---- remove-empty-lines ----
    Console.WriteLine("Remove empty lines? (y/n):");
    var removeEmpty = Console.ReadLine()?.Trim().ToLowerInvariant() == "y";

    // ---- author ----
    Console.WriteLine("Author name:");
    var author = Console.ReadLine()?.Trim() ?? "";

    // ---- שם קובץ ה-rsp ----
    Console.WriteLine("Response file name (without .rsp, or full path):");
    var rspName = Console.ReadLine()?.Trim() ?? "";
    if (string.IsNullOrWhiteSpace(rspName))
    {
        Console.WriteLine("Error: response file name is required.");
        Environment.ExitCode = 1;
        return;
    }
    if (!rspName.EndsWith(".rsp", StringComparison.OrdinalIgnoreCase))
        rspName += ".rsp";

    // ---- דחיית קלט שמכיל גרש (שובר את תחביר ה-rsp) ----
    if (output.Contains('"') || language.Contains('"') || author.Contains('"') || rspName.Contains('"'))
    {
        Console.WriteLine("Error: values cannot contain the double-quote character.");
        Environment.ExitCode = 1;
        return;
    }

    // ---- בניית הפקודה ----
    var parts = new List<string> { "fib", "bundle" };
    parts.Add($"--output \"{output}\"");
    parts.Add($"--language \"{language}\"");
    if (note) parts.Add("--note");
    parts.Add($"--sort {sort}");
    if (removeEmpty) parts.Add("--remove-empty-lines");
    if (!string.IsNullOrWhiteSpace(author)) parts.Add($"--author \"{author}\"");
    var commandText = string.Join(" ", parts);

    // ---- שמירת קובץ התגובה ----
    string rspPath;
    try
    {
        rspPath = Path.IsPathRooted(rspName)
            ? rspName
            : Path.Combine(Directory.GetCurrentDirectory(), rspName);
        rspPath = Path.GetFullPath(rspPath);

        var rspDir = Path.GetDirectoryName(rspPath);
        if (string.IsNullOrWhiteSpace(rspDir) || !Directory.Exists(rspDir))
        {
            Console.WriteLine($"Error: the response file directory does not exist: {rspDir}");
            Environment.ExitCode = 1;
            return;
        }

        File.WriteAllText(rspPath, commandText);
        Console.WriteLine($"Response file created: {rspPath}");
        Console.WriteLine($"Run it with: dotnet @{Path.GetFileName(rspPath)}");
    }
    catch (UnauthorizedAccessException)
    {
        Console.WriteLine("Error: no permission to write to that location.");
        Environment.ExitCode = 1;
    }
    catch (Exception ex)
    {
        Console.WriteLine("Error: " + ex.Message);
        Environment.ExitCode = 1;
    }
});

// ==== 5. פקודת שורש ====
var rootCommand = new RootCommand("Root command for File Bundler CLI");
rootCommand.AddCommand(bundleCommand);
rootCommand.AddCommand(createRspCommand);

await rootCommand.InvokeAsync(args);

// ==== פונקציות עזר ====
HashSet<string>? ResolveExtensions(string language, out string? error)
{
    error = null;
    var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var names = language
        .Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Trim())
        .Where(x => x.Length > 0)
        .ToList();

    if (names.Count == 0)
    {
        error = "No language was provided.";
        return null;
    }

    if (names.Any(x => x.Equals("all", StringComparison.OrdinalIgnoreCase)))
        return LanguageExtensions.Values
            .SelectMany(x => x)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    foreach (var name in names)
    {
        if (LanguageExtensions.TryGetValue(name, out var exts))
            result.UnionWith(exts);
        else
        {
            error = $"Unknown language '{name}'. Supported: all, {string.Join(", ", LanguageExtensions.Keys)}";
            return null;
        }
    }

    return result;
}

List<string> CollectFiles(string rootDir, HashSet<string> extensions)
{
    var skippedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "debug", "release", ".git", ".vs", "node_modules"
    };

    var result = new List<string>();
    var stack = new Stack<string>();
    stack.Push(rootDir);

    while (stack.Count > 0)
    {
        var current = stack.Pop();

        try
        {
            foreach (var file in Directory.GetFiles(current))
            {
                if (extensions.Contains(Path.GetExtension(file)))
                    result.Add(file);
            }

            foreach (var dir in Directory.GetDirectories(current))
            {
                var name = Path.GetFileName(dir);
                if (!skippedFolders.Contains(name))
                    stack.Push(dir);
            }
        }
        catch (UnauthorizedAccessException)
        {
            // אין הרשאה לתיקייה הזו — מדלגים עליה וממשיכים
        }
        catch (IOException)
        {
            // שגיאת קריאה — מדלגים וממשיכים
        }
    }

    return result;
}