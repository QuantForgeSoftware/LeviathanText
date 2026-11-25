using System.Globalization;
using System.Xml.Linq;
using LeviathanText.Contracts;

namespace LeviathanText.Formats;

internal sealed class PositionedDiplomaticText(IReadOnlyList<TextRevision> revisions)
{
    private readonly ILookup<EntityId, TextRevision> _revisions = revisions.ToLookup(revision => revision.Id);
    private int _invalidCount;

    public TextRevision? Resolve(NativeLine line)
    {
        var revision = NativeDiplomaticRevision.Resolve(line, _revisions);
        if (revision is null && line.DiplomaticRevisionId is not null)
            _invalidCount++;
        return revision;
    }

    public void AddLoss(XElement root)
    {
        if (_invalidCount > 0)
            root.AddFirst(new XComment("leviathan-loss invalid-current-l1-binding="
                + _invalidCount.ToString(CultureInfo.InvariantCulture)));
    }
}
