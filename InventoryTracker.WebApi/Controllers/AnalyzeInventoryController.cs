using Microsoft.AspNetCore.Mvc;

namespace InventoryTracker.WebApi.Controllers;

[ApiController]
[Route("analyze-inventory")]
public class AnalyzeInventoryController : ControllerBase
{
    [HttpPost(Name = "PostAnalyzeInventory")]
    public async Task<IActionResult> Post(IFormFile file)
    {
        using var stream = file.OpenReadStream();
        using var csvContentStream = new MemoryStream();
        await stream.CopyToAsync(csvContentStream);

        await stream.DisposeAsync();

        if (csvContentStream.Length == 0)
            return BadRequest("Empty file.");

        csvContentStream.Position = 0;
        var analyzer = new InventoryAnalyzer();
        try
        {
            var analysis = await analyzer.Analyze(csvContentStream);
            return Ok(analysis);
        }
        catch
        {
            // TODO: log exception
            return StatusCode(StatusCodes.Status500InternalServerError, "Unexpected error.");
        }
    }
}