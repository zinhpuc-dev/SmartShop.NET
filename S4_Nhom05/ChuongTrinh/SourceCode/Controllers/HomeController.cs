using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SmartShop.Business.Models;
using SmartShop.Business.Services;

namespace SmartShop.Web.Controllers;

public sealed class HomeController(CatalogService catalog) : Controller
{
    public IActionResult Index() => View(catalog.GetProducts());
    public IActionResult Products(string? q, string? category)
    {
        ViewBag.Query = q;
        ViewBag.Category = category;
        return View(catalog.GetProducts(q, category));
    }

    public IActionResult Detail(string id) => catalog.GetProduct(id) is { } product ? View(product) : NotFound();

    [Authorize(Roles = AccountRoles.Customer)]
    public IActionResult Cart() => View();

    [Authorize(Roles = AccountRoles.Customer)]
    public IActionResult Orders() => View();
}
