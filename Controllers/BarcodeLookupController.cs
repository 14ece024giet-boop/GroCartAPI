using System;
using System.Threading;
using System.Threading.Tasks;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BarcodeLookupController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IBarcodeValidationService _barcodeValidator;
        private readonly ILogger<BarcodeLookupController> _logger;

        public BarcodeLookupController(
            ApplicationDbContext db,
            IBarcodeValidationService barcodeValidator,
            ILogger<BarcodeLookupController> logger)
        {
            _db = db;
            _barcodeValidator = barcodeValidator;
            _logger = logger;
        }

        /// <summary>
        /// GET /api/BarcodeLookup/{barcode}
        /// Checks the master catalog database first (instant return, 0 AI cost).
        /// </summary>
        [HttpGet("{barcode}")]
        public async Task<IActionResult> LookupBarcode(string barcode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(barcode))
            {
                return BadRequest(new { success = false, message = "Barcode cannot be empty" });
            }

            var valResult = _barcodeValidator.Validate(barcode.Trim());
            string cleanBarcode = valResult.CleanBarcode;

            try
            {
                var existing = await _db.MasterProducts
                    .AsNoTracking()
                    .Include(m => m.Brand)
                    .Include(m => m.Category)
                    .FirstOrDefaultAsync(m => m.Barcode == cleanBarcode, cancellationToken);

                if (existing != null)
                {
                    _logger.LogInformation("Master DB hit for barcode {Barcode}: {Name}", cleanBarcode, existing.Name);
                    return Ok(new
                    {
                        success = true,
                        data = new
                        {
                            found = true,
                            barcode = cleanBarcode,
                            name = existing.Name,
                            brandName = existing.Brand?.Name ?? "Generic",
                            categoryName = existing.Category?.Name ?? "General Grocery",
                            unitSize = existing.UnitSize ?? "1 Unit",
                            imageUrl = existing.ImageUrl ?? "",
                            backImageUrl = existing.BackImageUrl ?? "",
                            suggestedMrp = existing.SuggestedMrp ?? 0m,
                            description = existing.Description ?? "",
                            source = "Master Database",
                            mfgDate = existing.MfgDate,
                            expiryDate = existing.ExpiryDate,
                            batchNumber = existing.BatchNumber
                        }
                    });
                }

                _logger.LogInformation("Barcode {Barcode} not found in master database.", cleanBarcode);
                return Ok(new
                {
                    success = true,
                    data = new
                    {
                        found = false,
                        barcode = cleanBarcode
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking barcode {Barcode}", cleanBarcode);
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}
