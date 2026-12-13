namespace TyperMan.Core;

// Shared publication boundary for future editor/publisher gameplay and developer testing.
// The host handles UI notification and persistence through the supplied commit callback.
public sealed class PublicationService(GameplayState state,Func<IReadOnlyList<string>> artworkIds,Action commit,
    Func<int,int>? choose=null,Func<DateTimeOffset>? clock=null)
{
    private string SelectArtwork()
    {
        var ids=artworkIds();if(ids.Count==0)throw new InvalidOperationException("No book artwork is available.");
        return ids[(choose??Random.Shared.Next)(ids.Count)];
    }
    public bool Publish(Manuscript manuscript, bool persist = true)
    {
        if(!state.Manuscripts.Contains(manuscript) || manuscript.Status is not (ManuscriptStatus.AwaitingEditor or ManuscriptStatus.Completed or ManuscriptStatus.Accepted)
            || manuscript.TargetWordCount<=0 || manuscript.EffectiveWordCount<manuscript.TargetWordCount) return false;
        string artwork=manuscript.BookArtworkId??SelectArtwork();
        PublicationCatalog.EnsureSequences(state.Manuscripts);
        long sequence=checked(state.Manuscripts.Select(m=>m.PublicationSequenceNumber).DefaultIfEmpty().Max()+1);
        manuscript.BookArtworkId=artwork;manuscript.PublicationSequenceNumber=sequence;
        manuscript.PublishedAt=(clock??(()=>DateTimeOffset.Now))();
        manuscript.Status=ManuscriptStatus.Published;
        if(state.ActiveManuscriptId==manuscript.Id)state.ActiveManuscriptId=null;
        if(persist)commit();return true;
    }
    public bool AssignMissingArtwork()
    {
        bool changed=false;
        foreach(var book in state.Manuscripts.Where(m=>!m.IsDemo && m.Status==ManuscriptStatus.Published && string.IsNullOrWhiteSpace(m.BookArtworkId)))
        {book.BookArtworkId=SelectArtwork();changed=true;}
        if(changed)commit();return changed;
    }
}
