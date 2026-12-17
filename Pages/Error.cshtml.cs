using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PassItOn.Pages;

/// <summary>
/// Shown for 403, 404, 400 (a form whose token expired) and any crash, without a stack trace.
/// It answers every method, because a failed POST is re-run here as a POST.
/// </summary>
[IgnoreAntiforgeryToken]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorModel : PageModel
{
    public int Code { get; private set; }

    public void OnGet(int? code) => Code = code ?? 500;

    public void OnPost(int? code) => OnGet(code);
}
