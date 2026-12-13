namespace TyperMan.Core;

// Display bookkeeping only: never changes status, writing totals, or publication dates.
public static class PublicationCatalog
{
    public static bool EnsureSequences(IEnumerable<Manuscript> manuscripts)
    {
        var published=manuscripts.Where(m=>!m.IsDemo && m.Status==ManuscriptStatus.Published).ToArray();
        var used=new HashSet<long>();
        long last=published.Select(m=>Math.Max(0,m.PublicationSequenceNumber)).DefaultIfEmpty().Max();
        bool changed=false;
        foreach(var book in published.OrderBy(m=>m.PublishedAt ?? DateTimeOffset.MinValue).ThenBy(m=>m.Id))
        {
            if(book.PublicationSequenceNumber>0 && used.Add(book.PublicationSequenceNumber)) continue;
            book.PublicationSequenceNumber=checked(++last); used.Add(last); changed=true;
        }
        return changed;
    }
    public static IReadOnlyDictionary<int,Manuscript> Visible(IEnumerable<Manuscript> manuscripts,int capacity)
    {
        if(capacity<=0) throw new ArgumentOutOfRangeException(nameof(capacity));
        var slots=new Dictionary<int,Manuscript>();
        foreach(var book in manuscripts.Where(m=>!m.IsDemo && m.Status==ManuscriptStatus.Published && m.PublicationSequenceNumber>0)
            .OrderBy(m=>m.PublicationSequenceNumber).ThenBy(m=>m.Id))
            slots[(int)((book.PublicationSequenceNumber-1)%capacity)]=book;
        return slots;
    }
    public static int Variant(Guid id,int count)
    {
        if(count<=0) throw new ArgumentOutOfRangeException(nameof(count));
        uint value=2166136261;
        foreach(byte b in id.ToByteArray()) value=unchecked((value^b)*16777619);
        return (int)(value%(uint)count);
    }
}
