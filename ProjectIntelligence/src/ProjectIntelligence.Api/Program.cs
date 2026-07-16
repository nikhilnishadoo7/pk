// See ProjectIntelligence.Analyzer/MsBuildRegistration.cs for why this must run before
// any Microsoft.CodeAnalysis.MSBuild type is touched, and before WebApplication.Build()
// pulls in the rest of the dependency graph.
using Microsoft.AspNetCore.Http.Features;
using ProjectIntelligence.Analyzer;
using ProjectIntelligence.Analyzer.Pipeline;
using ProjectIntelligence.Reporting;
using System.IO.Compression;

const string UploadPageHtml = """
<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8" />
  <title>.NET Project Intelligence Platform</title>
  <style>
    body { font-family: system-ui, sans-serif; max-width: 640px; margin: 3rem auto; padding: 0 1rem; }
    h1 { font-size: 1.4rem; }
    h2 { font-size: 1.05rem; margin-top: 2.5rem; }
    .drop { border: 2px dashed #999; border-radius: 8px; padding: 2rem 1rem; text-align: center; color: #666; }
    button { margin-top: 1rem; padding: 0.6rem 1.2rem; font-size: 1rem; cursor: pointer; }
    #status { margin-top: 1rem; white-space: pre-wrap; font-family: monospace; font-size: 0.85rem; }
    .hint { color: #888; font-size: 0.85rem; }
  </style>
</head>
<body>
  <h1>.NET Project Intelligence Platform</h1>
  <p>Analyze a .NET solution and get back a single <code>SOFTWARE_ANALYSIS_REPORT.md</code>.
     Works whether or not the solution has a <code>.sln</code>/<code>.slnx</code> file - if none
     is found, every <code>.csproj</code> under what you upload is analyzed directly.</p>

  <h2>Option A - Upload a .zip</h2>
  <form id="zipForm">
    <div class="drop">
      <input type="file" name="file" id="zipFile" accept=".zip" required />
    </div>
    <button type="submit">Analyze Zip</button>
  </form>

  <h2>Option B - Upload a folder</h2>
  <p class="hint">Select the top-level solution/project folder. Your browser will upload every
     file inside it (this can take a moment for large folders); nothing is zipped first.</p>
  <form id="folderForm">
    <div class="drop">
      <input type="file" id="folderFiles" webkitdirectory directory multiple required />
    </div>
    <button type="submit">Analyze Folder</button>
  </form>

  <div id="status"></div>
  <script>
    const status = document.getElementById('status');

    async function submitAndDownload(url, formData) {
      status.textContent = 'Uploading and analyzing... this can take a while for large solutions.';
      try {
        const res = await fetch(url, { method: 'POST', body: formData });
        if (!res.ok) {
          status.textContent = 'Error: ' + (await res.text());
          return;
        }
        const blob = await res.blob();
        const downloadUrl = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = downloadUrl;
        a.download = 'SOFTWARE_ANALYSIS_REPORT.md';
        document.body.appendChild(a);
        a.click();
        a.remove();
        status.textContent = 'Done - report downloaded.';
      } catch (err) {
        status.textContent = 'Request failed: ' + err;
      }
    }

    document.getElementById('zipForm').addEventListener('submit', (e) => {
      e.preventDefault();
      const fileInput = document.getElementById('zipFile');
      if (!fileInput.files.length) return;
      const formData = new FormData();
      formData.append('file', fileInput.files[0]);
      submitAndDownload('/analyze', formData);
    });

    document.getElementById('folderForm').addEventListener('submit', (e) => {
      e.preventDefault();
      const fileInput = document.getElementById('folderFiles');
      if (!fileInput.files.length) return;
      const formData = new FormData();
      for (const f of fileInput.files) {
        // webkitRelativePath (e.g. "MySolution/src/Foo.csproj") preserves folder structure;
        // passing it as the filename lets the server reconstruct the directory tree.
        formData.append('files', f, f.webkitRelativePath || f.name);
      }
      submitAndDownload('/analyze-folder', formData);
    });
  </script>
</body>
</html>
""";

try
{
    MsBuildRegistration.RegisterOrThrow(msg => Console.WriteLine(msg));
}
catch (InvalidOperationException ex)
{
    Console.Error.WriteLine(ex.Message);
    Environment.Exit(1);
}

var builder = WebApplication.CreateBuilder(args);

// Solutions (especially whole folders/zips) can be large - raise the default upload limits.
const long MaxUploadBytes = 500_000_000; // 500 MB
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = MaxUploadBytes);
builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = MaxUploadBytes;
    o.ValueCountLimit = 100_000;   // a folder upload can legitimately have thousands of files
    o.MultipartBoundaryLengthLimit = 1024;
});

var app = builder.Build();

app.MapGet("/", () => Results.Content(UploadPageHtml, "text/html"));

app.MapPost("/analyze", async (HttpRequest request) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest("Expected multipart/form-data with a 'file' field containing a .zip of the solution.");
    }

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");

    if (file is null || file.Length == 0)
    {
        return Results.BadRequest("No file uploaded. Use a multipart/form-data field named 'file'.");
    }

    if (!file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest("Only .zip uploads are supported here. Use /analyze-folder to upload a raw folder instead.");
    }

    var workDir = Path.Combine(Path.GetTempPath(), "project-intelligence-api-" + Guid.NewGuid().ToString("N"));
    var extractDir = Path.Combine(workDir, "extracted");
    Directory.CreateDirectory(extractDir);
    var zipPath = Path.Combine(workDir, "upload.zip");

    try
    {
        await using (var fs = File.Create(zipPath))
        {
            await file.CopyToAsync(fs);
        }

        ZipFile.ExtractToDirectory(zipPath, extractDir);

        return await RunAnalysisAsync(extractDir);
    }
    finally
    {
        try { Directory.Delete(workDir, recursive: true); } catch { /* best effort cleanup */ }
    }
})
.DisableAntiforgery();

app.MapPost("/analyze-folder", async (HttpRequest request) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest("Expected multipart/form-data with one or more 'files' fields (a folder upload).");
    }

    var form = await request.ReadFormAsync();
    var files = form.Files.GetFiles("files");

    if (files.Count == 0)
    {
        return Results.BadRequest("No files uploaded. Use a multipart/form-data field named 'files' (repeated once per file).");
    }

    var workDir = Path.Combine(Path.GetTempPath(), "project-intelligence-api-" + Guid.NewGuid().ToString("N"));
    var rootDir = Path.Combine(workDir, "root");
    Directory.CreateDirectory(rootDir);

    try
    {
        foreach (var file in files)
        {
            // FileName carries the browser-supplied relative path (see webkitRelativePath in the
            // upload page's script). Reject anything trying to escape the target directory.
            var relativePath = file.FileName.Replace('\\', '/');
            if (relativePath.Contains("..") || Path.IsPathRooted(relativePath))
            {
                Console.Error.WriteLine($"[analyze-folder] Skipping suspicious relative path: {relativePath}");
                continue;
            }

            var destPath = Path.Combine(rootDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
            var destDir = Path.GetDirectoryName(destPath);
            if (destDir is not null)
            {
                Directory.CreateDirectory(destDir);
            }

            await using var fs = File.Create(destPath);
            await file.CopyToAsync(fs);
        }

        return await RunAnalysisAsync(rootDir);
    }
    finally
    {
        try { Directory.Delete(workDir, recursive: true); } catch { /* best effort cleanup */ }
    }
})
.DisableAntiforgery();

app.Run();

async Task<IResult> RunAnalysisAsync(string inputDir)
{
    try
    {
        var pipeline = new AnalysisPipeline();
        var progress = new Progress<string>(msg => Console.WriteLine($"[analyze] {msg}"));
        var solutionModel = await pipeline.RunAsync(inputDir, progress);

        var markdown = new MarkdownReportGenerator().Generate(solutionModel);
        var bytes = System.Text.Encoding.UTF8.GetBytes(markdown);

        return Results.File(bytes, "text/markdown", "SOFTWARE_ANALYSIS_REPORT.md");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex);
        return Results.Problem(detail: ex.ToString(), title: "Analysis failed", statusCode: 500);
    }
}
