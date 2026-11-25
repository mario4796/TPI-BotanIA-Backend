using BotanIA.Application.Plans;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

internal static class PlanProblemDetails
{
    public static ProblemDetails ForPremiumFeature(string featureCode, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Función disponible en Plan Premium",
            Detail = detail
        };
        problem.Extensions["code"] = PlanErrorCodes.PremiumRequired;
        problem.Extensions["feature"] = featureCode;
        problem.Extensions["requiredPlan"] = "premium";
        return problem;
    }

    public static ProblemDetails ForPremiumFeature(PremiumFeatureRequiredException ex) =>
        ForPremiumFeature(ex.FeatureCode, ex.Message);

    public static ProblemDetails ForLimitExceeded(PlanLimitExceededException ex)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Límite del plan gratuito alcanzado",
            Detail = ex.Message
        };
        problem.Extensions["code"] = ex.LimitCode;
        problem.Extensions["feature"] = ex.FeatureCode;
        problem.Extensions["requiredPlan"] = "premium";
        problem.Extensions["used"] = ex.Used;
        problem.Extensions["limit"] = ex.Limit;
        if (ex.ResetsAt.HasValue)
        {
            problem.Extensions["resetsAt"] = ex.ResetsAt.Value;
        }
        return problem;
    }
}
