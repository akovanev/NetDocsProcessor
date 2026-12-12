using Akov.Chillout.Demo;
using Akov.Chillout.Demo.FileSystem;
using Akov.Chillout.Demo.Generation;

var docsFolder = Path.Combine(Directory.GetCurrentDirectory(), "Docs");

DirectoryHelper.PrepareFolder(docsFolder);

// Markdown pages for people and a compact outline for AI agents, from the same data.
int pages = DocsFileGenerator.Run(docsFolder, ConfigurationHelper.GetAssemblyPaths());

Console.WriteLine($"Done! {pages} files were written to {docsFolder}");
