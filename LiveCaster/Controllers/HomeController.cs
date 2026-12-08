using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using LiveCaster.Models;

namespace LiveCaster.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
    [HttpGet("/Presenter")]
    public IActionResult Presenter()
    {
        ViewData["Title"] = "Presenter Studio";
        return View();
    }
    // /Watch?code=AB12CD  — also accepts a pasted full link as the code
    [HttpGet("/Watch")]
    public IActionResult Watch(string? code)
    {
        ViewData["Title"] = "Watch Session";
        ViewData["RawCode"] = code ?? "";
        return View();
    }
    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}