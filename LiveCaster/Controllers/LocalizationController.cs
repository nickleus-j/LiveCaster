using System.Collections;
using System.Globalization;
using System.Resources;
using LiveCaster.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LiveCaster.Controllers;
/// <summary>
/// Assume contents returned by endpoints will be consumed by the public. Avoid sensetive information on these endpoints
/// </summary>
public class LocalizationController : Controller
{
    private readonly IStringLocalizer<Resources> _localizer;
    private LocalizationSearchService _localizationSearchService;

    public LocalizationController(LocalizationSearchService localizerService)
    {
        var options = Options.Create(new LocalizationOptions());
        var factory = new LoggerFactory();
        _localizationSearchService = localizerService;
        _localizer = new StringLocalizer<Resources>(new ResourceManagerStringLocalizerFactory(options,factory));
    }
    
    public JsonResult Index(string culture = "en-US")
    {
        var cultureInfo = new CultureInfo(culture);
        
        ResourceManager rm = Resources.ResourceManager;
        ResourceSet resourceSet = rm.GetResourceSet(cultureInfo, createIfNotExists: true, tryParents: true);

        var translations = new Dictionary<string, string>();

        if (resourceSet != null)
        {
            foreach (DictionaryEntry entry in resourceSet)
            {
                translations[entry.Key.ToString()] = entry.Value?.ToString() ?? string.Empty;
            }
        }

        return Json(translations); 
        
    }
    [HttpGet("/Localize/{key}")]
    public JsonResult Get(string? key,string culture = "en-US")
    {
        var cultureInfo = new CultureInfo(culture);
        
        ResourceManager rm = Resources.ResourceManager;
        IDictionary<string, string> result = new Dictionary<string, string>();
        string sureKey = key ?? "AppTitle";
        result.Add(new KeyValuePair<string, string>(sureKey,_localizer.GetString(sureKey, cultureInfo)));
        return Json(result);
    }
    [HttpGet("/FindLocale/{term}")]
    public JsonResult SearchLocale(string term,string culture = "en-US")
    {
        var cultureInfo = new CultureInfo(culture);
        
        ResourceManager rm = Resources.ResourceManager;
        ResourceSet resourceSet = rm.GetResourceSet(cultureInfo, createIfNotExists: true, tryParents: true);
        var translations = new Dictionary<string, string>();

        if (resourceSet != null)
        {
            foreach (DictionaryEntry entry in resourceSet)
            {
                translations[entry.Key.ToString()] = entry.Value?.ToString() ?? string.Empty;
            }
        }
        var results = _localizationSearchService.Search(translations, term);
        return Json(results);
    }
}