using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Services;

namespace TripMateAI.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IPlannerService, PlannerService>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<IBudgetService, BudgetService>();
        services.AddScoped<IContributionService, ContributionService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<ISettlementService, SettlementService>();
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IProfilePhotoService, ProfilePhotoService>();
        services.AddScoped<ITripInsightsService, TripInsightsService>();
        services.AddScoped<IAssistantService, AssistantService>();
        services.AddScoped<IInvitationReminderService, InvitationReminderService>();
        return services;
    }
}

