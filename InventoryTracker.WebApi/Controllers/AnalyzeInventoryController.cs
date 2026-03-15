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

        var analyzer = new InventoryAnalyzer();
        try
        {
            await analyzer.Analyze(csvContentStream);
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, ex.Message);
        }

        return Ok();
    }
}