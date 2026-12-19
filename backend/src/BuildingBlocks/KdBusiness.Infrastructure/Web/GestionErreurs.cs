using KdBusiness.SharedKernel;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace KdBusiness.Infrastructure.Web;

/// <summary>Traduit les erreurs connues en ProblemDetails (RFC 9457) ; les autres restent des 500 sans détail interne.</summary>
public sealed class GestionnaireErreursKd(IProblemDetailsService problemes) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int statut, string titre, string? regle) = exception switch
        {
            RegleMetierException rm => (StatusCodes.Status422UnprocessableEntity, rm.Message, rm.Regle),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "La donnée a été modifiée entre-temps : recharger puis réessayer.", null),
            _ => (0, string.Empty, null),
        };
        if (statut == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = statut;
        var contexte = new ProblemDetailsContext { HttpContext = httpContext, Exception = exception, ProblemDetails = { Status = statut, Title = titre } };
        if (regle is not null)
        {
            contexte.ProblemDetails.Extensions["regle"] = regle;
        }

        return await problemes.TryWriteAsync(contexte);
    }
}

public static class ResultatsHttp
{
    public static IResult VersHttp<T>(this Resultat<T> resultat, Func<T, IResult> succes) => resultat.EstSucces
        ? succes(resultat.Valeur!)
        : resultat.Erreur!.Code switch
        {
            "introuvable" => Results.Problem(statusCode: 404, title: resultat.Erreur.Message),
            "conflit" => Results.Problem(statusCode: 409, title: resultat.Erreur.Message),
            _ => Results.Problem(statusCode: 400, title: resultat.Erreur.Message),
        };
}
