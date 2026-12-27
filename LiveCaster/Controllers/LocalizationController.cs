using System.Collections;
using System.Globalization;
using System.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LiveCaster.Controllers;

public class LocalizationController : Controller
{
    private readonly IStringLocalizer<Resources> _localizer;
    //private readonly ILogger<LocalizationController> _logger;

    public LocalizationController()
    {
        var options = Options.Create(new LocalizationOptions());
        var factory = new LoggerFactory();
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
        ResourceSet resourceSet = rm.GetResourceSet(cultureInfo, createIfNotExists: true, tryParents: true);
        IDictionary<string, string> result = new Dictionary<string, string>();
        string sureKey = key ?? "AppTitle";
        result.Add(new KeyValuePair<string, string>(sureKey,resourceSet.GetString(sureKey)??Resources.Unknown));
        return Json(result);
    }
}