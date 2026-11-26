using BotanIA.Api.Controllers;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BotanIA.Api.Middleware;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequirePremiumPlanAttribute : TypeFilterAttribute
{
    public RequirePremiumPlanAttribute(string feature = "", string? detail = null)
        : base(typeof(RequirePremiumPlanFilter))
    {
        Feature = feature;
        Detail = detail;
        Arguments = [feature, detail ?? string.Empty];
    }

    public string Feature { get; }
    public string? Detail { get; }

    private sealed class RequirePremiumPlanFilter(
        IPlanEntitlementService entitlements,
        string feature,
        string detail) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var userId = context.HttpContext.User.GetRequiredUserId();
            var isPremium = await entitlements.IsPremiumAsync(userId, context.HttpContext.RequestAborted);
            if (!isPremium)
            {
                var message = !string.IsNullOrWhiteSpace(detail)
                    ? detail
                    : DefaultMessageFor(feature);
                context.Result = new ObjectResult(PlanProblemDetails.ForPremiumFeature(feature, message))
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }

            await next();
        }

        private static string DefaultMessageFor(string featureCode) => featureCode switch
        {
            PlanFeatures.Telegram => "La integración y alertas por Telegram son exclusivas del Plan Premium.",
            PlanFeatures.PlantCompatibility => "La compatibilidad entre plantas por ambiente es una función exclusiva del Plan Premium.",
            PlanFeatures.MultipleLocations => "Administrá múltiples jardines con Plan Premium.",
            PlanFeatures.HealthScans => "Los escaneos ilimitados de salud son exclusivos del Plan Premium.",
            _ => "Esta función requiere Plan Premium."
        };
    }
}
