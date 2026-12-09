using System.Globalization;
using System.Text;
using eShop.Catalog.Api.Abstractions;
using eShop.Catalog.Api.Products.ImportProducts;

namespace eShop.Catalog.Api.Services;

public sealed class ImportProductsReader : IImportProductsReader
{
    public IReadOnlyList<ImportedProduct> Read(Stream stream)
    {
        var rows = XlsxWorksheet.ReadRows(stream, "CHI PHÍ");
        var headerRowIndex = rows.FindIndex(row =>
            row.Cells.Values.Any(value => NormalizeHeader(value) == NormalizeHeader("Tên sản phẩm")));
        if (headerRowIndex < 0)
        {
            throw new InvalidDataException("The 'CHI PHÍ' worksheet must contain a 'Tên sản phẩm' header.");
        }

        var headers = rows[headerRowIndex].Cells.ToDictionary(
            cell => NormalizeHeader(cell.Value),
            cell => cell.Key,
            StringComparer.OrdinalIgnoreCase);
        var columns = GetColumns(headers);
        var products = new List<ImportedProduct>(rows.Count - headerRowIndex - 1);

        for (var index = headerRowIndex + 1; index < rows.Count; index++)
        {
            var worksheetRow = rows[index];
            var row = worksheetRow.Cells;
            var name = CellValue(row, columns.Name);
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var rowNumber = worksheetRow.RowNumber;
            var sewingCost = OptionalDecimal(row, columns.SewingCost, "SewingCost", rowNumber);
            var fabricCost = OptionalDecimal(row, columns.FabricCostAccessoriesCost, "FabricCostAccessoriesCost", rowNumber);
            var packagingCost = OptionalDecimal(row, columns.PackagingCost, "PackagingCost", rowNumber);
            var costPrice = OptionalDecimal(row, columns.CostPrice, "CostPrice", rowNumber);

            products.Add(new ImportedProduct(
                name,
                OptionalInteger(row, columns.Amount, "Amount", rowNumber),
                costPrice,
                sewingCost,
                fabricCost,
                packagingCost,
                OptionalValue(row, columns.Description),
                OptionalValue(row, columns.ImageFile),
                OptionalValue(row, columns.Categories)
                    .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList()));
        }

        if (products.Count == 0)
        {
            throw new InvalidDataException("The workbook does not contain any product rows.");
        }

        return products;
    }

    private static ImportColumns GetColumns(IReadOnlyDictionary<string, int> headers)
    {
        int Required(params string[] names)
        {
            foreach (var name in names)
            {
                if (headers.TryGetValue(NormalizeHeader(name), out var column))
                {
                    return column;
                }
            }

            throw new InvalidDataException($"Required column '{names[0]}' is missing from the 'CHI PHÍ' header row.");
        }

        int? Optional(params string[] names)
        {
            foreach (var name in names)
            {
                if (headers.TryGetValue(NormalizeHeader(name), out var column))
                {
                    return column;
                }
            }

            return null;
        }

        return new ImportColumns(
            Required("Name", "Product Name", "Tên sản phẩm"),
            Optional("Amount", "Quantity", "Số lượng", "Số lượng đặt may"),
            Required("CostPrice", "Cost Price", "Giá vốn/SP"),
            Required("SewingCost", "Sewing Cost", "Chi phí may/SP"),
            Required("FabricCostAccessoriesCost", "Fabric Cost Accessories Cost", "Fabric and Accessories Cost", "Vải + Phụ liệu/SP"),
            Required("PackagingCost", "Packaging Cost", "Đóng gói/SP"),
            Optional("Description", "Mô tả"),
            Optional("ImageFile", "Image File", "Hình ảnh"),
            Optional("Categories", "Category", "Danh mục"));
    }

    private static string NormalizeHeader(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        return string.Concat(decomposed
                .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                .Where(char.IsLetterOrDigit))
            .ToLowerInvariant();
    }

    private static string CellValue(IReadOnlyDictionary<int, string> row, int column) =>
        row.TryGetValue(column, out var value) ? value.Trim() : string.Empty;

    private static string OptionalValue(IReadOnlyDictionary<int, string> row, int? column) =>
        column is null ? string.Empty : CellValue(row, column.Value);

    private static decimal OptionalDecimal(IReadOnlyDictionary<int, string> row, int column, string field, int rowNumber)
    {
        var value = CellValue(row, column);
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new InvalidDataException($"Row {rowNumber}: '{field}' must be a valid number.");
    }

    private static int OptionalInteger(IReadOnlyDictionary<int, string> row, int? column, string field, int rowNumber)
    {
        if (column is null || string.IsNullOrWhiteSpace(CellValue(row, column.Value)))
        {
            return 0;
        }

        var value = CellValue(row, column.Value);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new InvalidDataException($"Row {rowNumber}: '{field}' must be a whole number.");
    }

    private sealed record ImportColumns(
        int Name,
        int? Amount,
        int CostPrice,
        int SewingCost,
        int FabricCostAccessoriesCost,
        int PackagingCost,
        int? Description,
        int? ImageFile,
        int? Categories);
}