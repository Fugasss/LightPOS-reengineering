#:package Markdig@1.6.0
// A documentation tool, not part of the product: it pins its one package here instead of in
// Directory.Packages.props.
#:property ManagePackageVersionsCentrally=false
// File-based apps default to Native AOT, which this tool does not need.
#:property PublishAot=false

// Converts docs/report/report.md into a standalone HTML page that Edge prints to PDF.
// Relative links point into the repository on GitHub, because a PDF has no folder next to it.
// Usage: dotnet run scripts/report/ReportToHtml.cs -- <report.md> <out.html> <repository blob URL of docs/report/>

using System.Net;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: ReportToHtml <report.md> <out.html> <base URL>");
    return 2;
}

var markdown = File.ReadAllText(args[0]);
var baseUri = new Uri(args[2].EndsWith('/') ? args[2] : args[2] + "/");
var pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
var document = Markdown.Parse(markdown, pipeline);

foreach (var link in document.Descendants<LinkInline>())
{
    if (link.Url is { Length: > 0 } url && !url.StartsWith('#') && !Uri.IsWellFormedUriString(url, UriKind.Absolute))
    {
        link.Url = new Uri(baseUri, url).ToString();
    }
}

var title = document.Descendants<HeadingBlock>().FirstOrDefault(h => h.Level == 1)?.Inline?.FirstChild?.ToString() ?? "Report";
var body = document.ToHtml(pipeline);
var css = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "report.css"));

File.WriteAllText(args[1], $"""
    <!doctype html>
    <html lang="en">
    <head>
    <meta charset="utf-8">
    <title>{WebUtility.HtmlEncode(title)}</title>
    <style>
    {css}
    </style>
    </head>
    <body>
    {body}
    </body>
    </html>
    """);
return 0;
