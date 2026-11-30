using Jumbo.ApiClient;

namespace Jumbo.Services;

/// <summary>"Is this a learner who has not learned a single word yet?" (the first steps are shown only to them; the welcome-back window is for the others). Teachers and signed-out visitors are never new learners.</summary>
public static class FirstSteps
{
    public static async Task<bool> IsNewLearnerAsync()
    {
        if (!UserSession.IsRegistered) return false;
        try
        {
            var api = IPlatformApplication.Current!.Services.GetRequiredService<LpApiClient>();
            var summary = await api.GetLearningSummaryAsync();
            return summary is { HasStarted: false };
        }
        catch { return false; }
    }
}
