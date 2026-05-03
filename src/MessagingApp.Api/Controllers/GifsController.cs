using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MessagingApp.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class GifsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;
    private readonly ILogger<GifsController> _logger;

    public GifsController(IConfiguration configuration, IHttpClientFactory httpClientFactory, ILogger<GifsController> logger)
    {
        _configuration = configuration;
        _httpClient = httpClientFactory.CreateClient();
        _logger = logger;
    }

    [HttpGet("search")]
    public async Task<IActionResult> SearchGifs([FromQuery] string q, [FromQuery] int limit = 20, [FromQuery] int offset = 0)
    {
        try
        {
            var apiKey = _configuration["GiphySettings:ApiKey"];
            if (string.IsNullOrEmpty(apiKey))
            {
                return BadRequest(new { error = "Giphy API key not configured" });
            }

            var url = $"https://api.giphy.com/v1/gifs/search?api_key={apiKey}&q={Uri.EscapeDataString(q)}&limit={limit}&offset={offset}&rating=g&lang=en";
            
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Giphy API request failed with status: {StatusCode}", response.StatusCode);
                return StatusCode((int)response.StatusCode, new { error = "Failed to fetch GIFs from Giphy" });
            }

            var content = await response.Content.ReadAsStringAsync();
            return Content(content, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching GIFs: {Message}", ex.Message);
            return StatusCode(500, new { error = "Internal server error while searching GIFs" });
        }
    }

    [HttpGet("trending")]
    public async Task<IActionResult> GetTrendingGifs([FromQuery] int limit = 20, [FromQuery] int offset = 0)
    {
        try
        {
            var apiKey = _configuration["GiphySettings:ApiKey"];
            if (string.IsNullOrEmpty(apiKey))
            {
                return BadRequest(new { error = "Giphy API key not configured" });
            }

            var url = $"https://api.giphy.com/v1/gifs/trending?api_key={apiKey}&limit={limit}&offset={offset}&rating=g";
            
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Giphy API request failed with status: {StatusCode}", response.StatusCode);
                return StatusCode((int)response.StatusCode, new { error = "Failed to fetch trending GIFs from Giphy" });
            }

            var content = await response.Content.ReadAsStringAsync();
            return Content(content, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching trending GIFs: {Message}", ex.Message);
            return StatusCode(500, new { error = "Internal server error while fetching trending GIFs" });
        }
    }
}
