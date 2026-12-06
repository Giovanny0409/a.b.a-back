using BackendAba.Models;
using BackendAba.Services;
using Microsoft.AspNetCore.Mvc;

namespace BackendAba.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(PosStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<Product>> GetAll()
    {
        return Ok(store.GetProducts());
    }

    [HttpGet("purchase-defaults")]
    public ActionResult<IReadOnlyList<ProductPurchaseDefaults>> GetPurchaseDefaults()
    {
        return Ok(store.GetPurchaseDefaults());
    }

    [HttpPost]
    public ActionResult<Product> Create(CreateProductRequest request)
    {
        try
        {
            var product = store.AddProduct(request);
            return CreatedAtAction(nameof(GetAll), new { id = product.Id }, product);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
