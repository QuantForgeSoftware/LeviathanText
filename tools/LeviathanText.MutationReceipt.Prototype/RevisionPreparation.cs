using LeviathanText.Core.Text;

namespace LeviathanText.MutationReceipt.Prototype;

// Deliberately a modeled publication document, not NativeProject or a production schema.
public sealed record RevisionState(string Id, string LineId, string Layer, string? ParentRevisionId,
    string Text, string AccountId);
public sealed record LineState(string Id, string? L1RevisionId = null, string? L2RevisionId = null);
public sealed record ProjectState(string Id, IReadOnlyList<LineState> Lines, IReadOnlyList<RevisionState> Revisions);
public sealed record PreparedRevision(ProjectState Project, RevisionState Revision, bool Merged);

public static class RevisionPreparation
{
    public const int MaximumRevisions = 4096, MaximumProjectBytes = 2_097_152;

    public static PreparedRevision Prepare(ProjectState project, AppendOperationV1 request, string actorId,
        string revisionId)
    {
        MutationFingerprint.Validate(request);
        if (project.Id != request.ProjectId || !MutationFingerprint.Entity(revisionId, "rev")
            || project.Revisions.Any(x => x.Id == revisionId))
            throw new ReceiptContractException("InvalidTarget");
        var line = project.Lines.SingleOrDefault(x => x.Id == request.LineId)
            ?? throw new ReceiptContractException("InvalidTarget");
        if (project.Revisions.Count >= MaximumRevisions) throw new ReceiptContractException("CapacityExceeded");
        var currentId = request.Layer == "L1Diplomatic" ? line.L1RevisionId : line.L2RevisionId;
        var current = currentId is null ? null : project.Revisions.SingleOrDefault(r => r.Id == currentId
            && r.LineId == request.LineId && r.Layer == request.Layer)
            ?? throw new ReceiptContractException("EvidenceUnavailable");
        var text = request.Text;
        bool merged = false;
        if (!request.Merge)
        {
            if (currentId != request.RequestedParentRevisionId) throw new ReceiptContractException("RevisionConflict");
        }
        else if (request.RequestedParentRevisionId is null)
        {
            if (current is not null) throw new ReceiptContractException("RevisionConflict");
        }
        else
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var ancestor = current;
            while (ancestor is not null && ancestor.Id != request.RequestedParentRevisionId)
            {
                if (!visited.Add(ancestor.Id)) throw new ReceiptContractException("EvidenceUnavailable");
                ancestor = ancestor.ParentRevisionId is null ? null : project.Revisions.SingleOrDefault(r =>
                    r.Id == ancestor.ParentRevisionId && r.LineId == request.LineId && r.Layer == request.Layer);
            }
            if (ancestor is null) throw new ReceiptContractException("RevisionConflict");
            if (ancestor.Id != currentId)
            {
                var result = ThreeWayMerge.Merge(ancestor.Text, request.Text, current!.Text);
                if (!result.Success) throw new ReceiptContractException("RevisionConflict");
                text = result.Text; merged = text != request.Text;
            }
        }
        MutationFingerprint.TextBytes(text);
        var revision = new RevisionState(revisionId, request.LineId, request.Layer, currentId, text, actorId);
        var updated = line with
        {
            L1RevisionId = request.Layer == "L1Diplomatic" ? revisionId : line.L1RevisionId,
            L2RevisionId = request.Layer == "L2Editorial" ? revisionId : line.L2RevisionId,
        };
        return new(project with
        {
            Lines = project.Lines.Select(x => x.Id == line.Id ? updated : x).ToArray(),
            Revisions = project.Revisions.Append(revision).ToArray(),
        }, revision, merged);
    }
}
