using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace eShop.Catalog.Api.Services;

internal sealed record WorksheetRow(int RowNumber, Dictionary<int, string> Cells);

/// <summary>Reads the non-empty rows of one worksheet in an .xlsx file.</summary>
internal static class XlsxWorksheet
{
    private static readonly XNamespace SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationshipNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static List<WorksheetRow> ReadRows(Stream stream, string worksheetName)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var sharedStrings = ReadSharedStrings(archive);
        var worksheetPath = FindWorksheetPath(archive, worksheetName);
        var worksheetEntry = archive.GetEntry(worksheetPath)
            ?? throw new InvalidDataException("The workbook does not contain a worksheet.");
        using var worksheetStream = worksheetEntry.Open();
        var worksheet = XDocument.Load(worksheetStream);
        return worksheet
            .Descendants(SpreadsheetNamespace + "row")
            .Select(row => new WorksheetRow((int?)row.Attribute("r") ?? 0, ReadRow(row, sharedStrings)))
            .Where(row => row.Cells.Count > 0)
            .ToList();
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return [];
        }

        using var stream = entry.Open();
        return XDocument.Load(stream)
            .Descendants(SpreadsheetNamespace + "si")
            .Select(item => string.Concat(item.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value)))
            .ToList();
    }

    private static string FindWorksheetPath(ZipArchive archive, string worksheetName)
    {
        using var workbookStream = (archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidDataException("The file is not a valid Excel workbook."))
            .Open();
        var sheet = XDocument.Load(workbookStream)
            .Descendants(SpreadsheetNamespace + "sheet")
            .FirstOrDefault(item => string.Equals((string?)item.Attribute("name"), worksheetName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"The workbook does not contain a '{worksheetName}' worksheet.");
        var relationshipId = (string?)sheet.Attribute(RelationshipNamespace + "id")
            ?? throw new InvalidDataException("The workbook worksheet relationship is missing.");

        using var relationshipsStream = (archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidDataException("The workbook worksheet relationships are missing."))
            .Open();
        var relationship = XDocument.Load(relationshipsStream)
            .Root?
            .Elements(PackageRelationshipNamespace + "Relationship")
            .FirstOrDefault(item => (string?)item.Attribute("Id") == relationshipId);
        var target = (string?)relationship?.Attribute("Target")
            ?? throw new InvalidDataException($"The '{worksheetName}' worksheet could not be resolved.");

        var normalizedTarget = target.Replace('\\', '/');
        if (normalizedTarget.StartsWith("/", StringComparison.Ordinal))
        {
            return normalizedTarget.TrimStart('/');
        }

        var path = $"xl/{normalizedTarget}";
        var segments = new List<string>();
        foreach (var segment in path.Split('/'))
        {
            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    throw new InvalidDataException("The worksheet path is invalid.");
                }

                segments.RemoveAt(segments.Count - 1);
            }
            else if (segment != ".")
            {
                segments.Add(segment);
            }
        }

        return string.Join('/', segments);
    }

    private static Dictionary<int, string> ReadRow(XElement row, IReadOnlyList<string> sharedStrings)
    {
        var cells = new Dictionary<int, string>();
        foreach (var cell in row.Elements(SpreadsheetNamespace + "c"))
        {
            var reference = (string?)cell.Attribute("r")
                ?? throw new InvalidDataException("A worksheet cell is missing its reference.");
            var column = GetColumnIndex(reference);
            var type = (string?)cell.Attribute("t");
            string value;
            if (type == "inlineStr")
            {
                value = string.Concat(cell.Descendants(SpreadsheetNamespace + "t").Select(text => text.Value));
            }
            else
            {
                var rawValue = (string?)cell.Element(SpreadsheetNamespace + "v") ?? string.Empty;
                if (type == "s" && int.TryParse(rawValue, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                {
                    if (index < 0 || index >= sharedStrings.Count)
                    {
                        throw new InvalidDataException($"Shared string index '{index}' is out of range.");
                    }

                    value = sharedStrings[index];
                }
                else
                {
                    value = rawValue;
                }
            }

            cells[column] = value;
        }

        return cells;
    }

    private static int GetColumnIndex(string cellReference)
    {
        var column = 0;
        foreach (var character in cellReference)
        {
            if (!char.IsAsciiLetter(character))
            {
                break;
            }

            column = checked(column * 26 + char.ToUpperInvariant(character) - 'A' + 1);
        }

        if (column == 0)
        {
            throw new InvalidDataException($"Invalid worksheet cell reference '{cellReference}'.");
        }

        return column - 1;
    }
}
