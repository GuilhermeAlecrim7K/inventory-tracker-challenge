using TinyCsvParser;
using TinyCsvParser.Models;
using TinyCsvParser.TypeConverters;

namespace InventoryTracker.WebApi;

public enum StockMovementType { Invalid, In, Out }

public class StockMovement
{
    public ulong UnixTimestamp { get; init; }
    public string ProductId { get; init; } = null!;
    public string ProductName { get; init; } = null!;
    public StockMovementType Type { get; init; }
    public int Quantity { get; init; }
}

public class StockMovementCsvMapping : CsvMapping<StockMovement>
{
    private class StockMovementTypeTypeConverter : ITypeConverter<StockMovementType>
    {
        public Type TargetType => typeof(StockMovementType);

        public bool TryConvert(ReadOnlySpan<char> value, out StockMovementType result)
        {
            var str = new string(value);

            result = StockMovementType.Invalid;
            if (str == "in")
                result = StockMovementType.In;
            else if (str == "out")
                result = StockMovementType.Out;
            else
                return false;

            return true;
        }
    }

    public StockMovementCsvMapping()
    {
        MapProperty("timestamp", x => x.UnixTimestamp);
        MapProperty("product_id", x => x.ProductId);
        MapProperty("product_name", x => x.ProductName);
        MapProperty("type", x => x.Type, new StockMovementTypeTypeConverter());
        MapProperty("quantity", x => x.Quantity);
    }
}

public class StockDto
{
    public required string product_id { get; init; }
    public required string product_name { get; init; }
    public int quantity { get; set; }
}

public class AnomalyDto
{
    public required string product_id { get; init; }
    public required string product_name { get; init; }
    public required string message { get; init; }
}

public class AnalysisResult
{
    private readonly List<StockDto> _stock = [];
    private readonly List<StockDto> _lowStock = [];
    private readonly List<AnomalyDto> _anomalies = [];

    public void AddStock(StockDto stock) => _stock.Add(stock);

    public void AddStockWithLowQuantity(StockDto stock) =>
        _lowStock.Add(stock);

    public void AddNegativeStockAnomaly(StockDto stock) =>
        _anomalies.Add(new AnomalyDto()
        {
            product_id = stock.product_id,
            product_name = stock.product_name,
            message = "Stock went negative",
        });

    public IEnumerable<StockDto> stock => _stock.AsReadOnly();
    public IEnumerable<StockDto> low_stock => _lowStock.AsReadOnly();
    public IEnumerable<AnomalyDto> anomalies => _anomalies.AsReadOnly();
}

public class InventoryAnalyzer
{
    private const int MINIMUM_NUMBER_OF_UNITS_THRESHOLD = 10;

    private async IAsyncEnumerable<StockMovement> EnumerateStockMovements(Stream content)
    {
        var csvOptions = CsvOptions.Rfc4180 with
        {
            Delimiter = ',',
            Encoding = System.Text.Encoding.UTF8,
            SkipHeader = true,
        };

        var csvParser = new CsvParser<StockMovement>(csvOptions, new StockMovementCsvMapping());

        var records = csvParser.ReadFromStream(content).ToList();

        foreach (var r in records)
        {
            if (!r.IsSuccess)
            {
                // TODO: log record and error message
                continue;
            }

            yield return r.Result;
        }
    }

    public async Task<AnalysisResult> Analyze(Stream content)
    {
        var movementsById = new Dictionary<string, List<StockMovement>>();

        await foreach (var m in EnumerateStockMovements(content))
        {
            if (!movementsById.ContainsKey(m.ProductId))
                movementsById[m.ProductId] = new();

            movementsById[m.ProductId].Add(m);
        }

        var analysisResult = new AnalysisResult();
        var stockMovementComparerByTimestamp = Comparer<StockMovement>.Create((left, right) => left.UnixTimestamp.CompareTo(right.UnixTimestamp));
        foreach (var stockMovements in movementsById.Values)
        {
            stockMovements.Sort(stockMovementComparerByTimestamp);
            var isNegativeStockAnomaly = false;
            var stock = new StockDto()
            {
                product_id = stockMovements[0].ProductId,
                product_name = stockMovements[0].ProductName,
                quantity = 0,
            };

            foreach (var stockMovement in stockMovements)
            {
                if (stockMovement.Type == StockMovementType.In)
                    stock.quantity += stockMovement.Quantity;
                else
                    stock.quantity -= stockMovement.Quantity;

                if (stock.quantity < 0)
                {
                    isNegativeStockAnomaly = true;
                    break;
                }
            }
            if (isNegativeStockAnomaly)
                analysisResult.AddNegativeStockAnomaly(stock);
            else if (stock.quantity < MINIMUM_NUMBER_OF_UNITS_THRESHOLD)
                analysisResult.AddStockWithLowQuantity(stock);
            else
                analysisResult.AddStock(stock);
        }
        return analysisResult;
    }
}