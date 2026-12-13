namespace Inis.Core.Effects;

/// <summary>
/// A rough, deterministic "how useful is this card" ranking (higher is better). Used wherever the
/// engine must make a choice on a player's behalf (which card to discard, give away or keep from a
/// draw) and by the AI. Unknown cards rank in the middle.
/// </summary>
public static class CardValue
{
    private static readonly string[] Best =
    {
        // strongest first
        "epic.the_otherworld", "epic.nuada_silverhand", "epic.manannans_horses", "epic.the_dagda",
        "action.conquest", "action.new_clans", "epic.eriu", "epic.dagdas_harp", "action.sanctuary",
        "action.citadel", "epic.balors_eye", "epic.stone_of_fal", "action.craftsmen_peasants",
        "action.new_alliance", "action.geis", "epic.oengus_ploy", "epic.tale_of_cuchulain",
        "epic.battle_of_moytura", "epic.kernunos_sanctuary", "action.migration", "action.exploration",
        "epic.tailtus_land", "epic.children_of_dana", "epic.dagdas_club", "epic.lug_samildanach",
        "epic.strengs_resolve", "action.warlord", "epic.the_morrigan", "epic.ogmas_eloquence",
        "epic.breas_tyranny", "epic.maeves_wealth", "epic.dagdas_cauldron", "epic.tuans_memory",
        "action.bard", "action.master_craftsman", "action.scouts_spies", "action.emissaries",
        "action.raid", "action.festival", "epic.diarmuid_grainne", "epic.the_fianna",
        "epic.champions_share", "epic.cathbads_word", "action.druid", "epic.battle_frenzy",
        "epic.lugs_spear", "epic.deirdres_beauty",
    };

    private static readonly Dictionary<string, int> Rank =
        Best.Select((id, i) => (id, score: 1000 - i)).ToDictionary(x => x.id, x => x.score);

    public static int Of(string cardId) => Rank.TryGetValue(cardId, out var r) ? r : 500;

    /// <summary>The least valuable card among <paramref name="cards"/> (stable on ties), or null.</summary>
    public static string? Worst(IEnumerable<string> cards)
        => cards.Select((c, i) => (c, i)).OrderBy(x => Of(x.c)).ThenBy(x => x.i).Select(x => x.c).FirstOrDefault();

    /// <summary>The most valuable card among <paramref name="cards"/> (stable on ties), or null.</summary>
    public static string? BestOf(IEnumerable<string> cards)
        => cards.Select((c, i) => (c, i)).OrderByDescending(x => Of(x.c)).ThenBy(x => x.i).Select(x => x.c).FirstOrDefault();
}
