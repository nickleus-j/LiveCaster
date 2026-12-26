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
        
        // Replace 'MyProject.Resources.Labels' with your generated .resx class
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

        // In .NET Framework MVC, include JsonRequestBehavior.AllowGet
        return Json(translations); 
        
    }
}