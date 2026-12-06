using Froststrap.Utility.RoValra;

namespace Froststrap.Integrations
{
    public sealed record RegionChoice(string Id, string Label);

    public static class MatchmakingRegions
    {
        public const string NearestId = "Auto";

        public static async Task<IReadOnlyList<RegionChoice>> LoadAsync(CancellationToken cancellationToken = default)
        {
            var ranked = await RegionPingService.GetRegionsAsync(measureLive: false, ct: cancellationToken);
            var choices = new List<RegionChoice>();
            string nearest = ranked.Count > 0 ? ranked[0].DisplayName : "closest region";
            choices.Add(new RegionChoice(NearestId, $"Nearest · {nearest}"));

            foreach (var region in ranked)
                choices.Add(new RegionChoice(region.Key, region.DisplayName));

            return choices;
        }

        public static RegionChoice Resolve(IReadOnlyList<RegionChoice> choices, string? saved)
        {
            if (choices.Count == 0)
                return new RegionChoice(NearestId, "Nearest");

            if (string.IsNullOrWhiteSpace(saved)
                || saved.Equals(NearestId, StringComparison.OrdinalIgnoreCase)
                || saved.Equals(Strings.Common_Auto, StringComparison.OrdinalIgnoreCase))
                return choices[0];

            return choices.FirstOrDefault(choice =>
                       choice.Id.Equals(saved, StringComparison.OrdinalIgnoreCase)
                       || choice.Label.Equals(saved, StringComparison.OrdinalIgnoreCase)
                       || choice.Id.Contains(saved, StringComparison.OrdinalIgnoreCase)
                       || saved.Contains(choice.Id, StringComparison.OrdinalIgnoreCase))
                   ?? choices[0];
        }
    }
}
