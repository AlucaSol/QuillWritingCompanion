namespace TyperMan.Core;
public static class EditorialConfig
{
    public static TimeSpan ResponseDelay { get; }=TimeSpan.FromHours(60);
    public static TimeSpan ReadRetention { get; }=TimeSpan.FromHours(12);
    public static TimeSpan AcceleratedDelay { get; }=TimeSpan.FromSeconds(30);
}
public sealed class Letter
{
    public Guid LetterId {get;set;}=Guid.NewGuid();
    public string LetterType {get;set;}="EditorialAcceptance";
    public string Subject {get;set;}="";
    public string Body {get;set;}="";
    public DateTimeOffset ReceivedAt {get;set;}
    public DateTimeOffset? FirstReadAt {get;set;}
    public DateTimeOffset? DeleteAt {get;set;}
    public Guid? AssociatedManuscriptId {get;set;}
    public bool AssociatedActionCompleted {get;set;}
    public string BookTitle {get;set;}="";
    public BookGenre? Genre {get;set;}
    public string WritingStyle {get;set;}="";
    public string SenderName {get;set;}="";
    public bool IsRead => FirstReadAt.HasValue;
}
public sealed class EditorialService(GameplayState state,LetterReceiptService receipts,Func<Manuscript,bool> publish,Action commit,
    Func<DateTimeOffset>? clock=null,LetterContentService? content=null,Func<int,int>? chooseBook=null,Func<double>? chance=null)
{
    private readonly LetterContentService Content=content??new LetterContentService();
    private DateTimeOffset Now => (clock??(()=>DateTimeOffset.UtcNow))();
    public event Action? Changed;
    public IEnumerable<Letter> OrderedInbox=>state.Inbox.OrderBy(l=>l.IsRead).ThenBy(l=>l.IsRead?l.FirstReadAt:DateTimeOffset.MinValue)
        .ThenByDescending(l=>l.IsRead?DateTimeOffset.MinValue:l.ReceivedAt).ThenBy(l=>l.LetterId);
    public DateTimeOffset? NextDeadline=>state.Manuscripts.Where(m=>m.Status==ManuscriptStatus.AwaitingEditor).Select(m=>m.EditorialResponseAt)
        .Concat(state.Inbox.Where(l=>l.IsRead).Select(l=>l.DeleteAt)).Append(state.NextFanMailAt).Where(d=>d.HasValue).Min();
    public bool CanAccelerate=>state.Manuscripts.Any(m=>m.Status==ManuscriptStatus.AwaitingEditor);
    public void Check()
    {
        bool changed=false;var now=Now;
        foreach(var m in state.Manuscripts.Where(m=>m.Status==ManuscriptStatus.AwaitingEditor).ToArray())
        {
            if(m.EditorialResponseAt is null){m.EditorialResponseAt=(m.SentToEditorAt??m.CompletedAt??now)+EditorialConfig.ResponseDelay;changed=true;}
            if(m.EditorialResponseAt>now)continue;
            m.AcceptedAt=now;m.Status=ManuscriptStatus.Accepted;changed=true;
        }
        // Recover accepted records lacking a letter; receipt identity survives inbox expiry.
        foreach(var m in state.Manuscripts.Where(m=>m.Status==ManuscriptStatus.Accepted))
        {
            if(state.Inbox.Any(l=>l.AssociatedManuscriptId==m.Id && l.LetterType=="EditorialAcceptance") || state.ReceivedLetterIds.Contains(m.Id))continue;
            var letter=Content.Compose(m,state,now,false);letter.LetterId=m.Id;state.Inbox.Add(letter);
            receipts.Receive(m.Id,false);changed=true;
        }
        foreach(var l in state.Inbox.Where(l=>l.IsRead && l.DeleteAt is null)){l.DeleteAt=l.FirstReadAt+EditorialConfig.ReadRetention;changed=true;}
        changed|=state.Inbox.RemoveAll(l=>l.IsRead && l.DeleteAt<=now)>0;
        changed|=ProcessFanMail(now);
        if(changed)commit();Changed?.Invoke();
    }
    public bool Open(Guid id)
    {
        Check();var letter=state.Inbox.FirstOrDefault(l=>l.LetterId==id);if(letter is null)return false;
        if(letter.LetterType=="EditorialAcceptance" && !letter.AssociatedActionCompleted)
        {
            var m=state.Manuscripts.FirstOrDefault(m=>m.Id==letter.AssociatedManuscriptId);
            if(m is null || (m.Status!=ManuscriptStatus.Published && (m.Status!=ManuscriptStatus.Accepted || !publish(m))))return false;
            letter.AssociatedActionCompleted=true;
        }
        if(!letter.IsRead){letter.FirstReadAt=Now;letter.DeleteAt=letter.FirstReadAt+EditorialConfig.ReadRetention;}
        ProcessFanMail(Now);commit();Changed?.Invoke();return true;
    }
    public void Accelerate()
    {
        var m=state.Manuscripts.Where(m=>m.Status==ManuscriptStatus.AwaitingEditor).OrderByDescending(m=>m.SentToEditorAt??m.CompletedAt).FirstOrDefault();
        if(m is null)return;
        var existing=m.EditorialResponseAt??(m.SentToEditorAt??m.CompletedAt??Now)+EditorialConfig.ResponseDelay;
        m.EditorialResponseAt=existing<Now+EditorialConfig.AcceleratedDelay?existing:Now+EditorialConfig.AcceleratedDelay;
        commit();Changed?.Invoke();
    }
    private Manuscript[] EligibleBooks()=>PublicationCatalog.Visible(state.Manuscripts,LibraryLayoutConfig.Default.Capacity).Values.Where(m=>Content.HasFan(m.BookGenre)).ToArray();
    private int FanCount=>state.Inbox.Count(l=>!l.IsRead && (l.LetterType is "FanMail" or "Unusual"));
    public bool CanReceiveFan=>FanCount<Content.Capacity && EligibleBooks().Length>0;
    public bool CanReceiveUnusual=>CanReceiveFan && Content.HasUnusual && !state.Inbox.Any(l=>l.LetterType=="Unusual" && !l.IsRead);
    private bool AddFan(DateTimeOffset received,bool forceUnusual=false)
    {
        var books=EligibleBooks();if(FanCount>=Content.Capacity || books.Length==0)return false;
        bool unusual=CanReceiveUnusual && (forceUnusual || (chance??Random.Shared.NextDouble)()<Content.UnusualProbability);
        var letter=Content.Compose(books[(chooseBook??Random.Shared.Next)(books.Length)],state,received,true,unusual);
        state.Inbox.Add(letter);receipts.Receive(letter.LetterId,false);return true;
    }
    private bool ProcessFanMail(DateTimeOffset now)
    {
        var books=EligibleBooks();
        if(books.Length==0 || FanCount>=Content.Capacity)
        {
            bool changed=state.NextFanMailAt!=null || !state.FanMailBlocked;
            state.NextFanMailAt=null;state.FanMailBlocked=true;return changed;
        }
        bool updated=false;
        if(state.NextFanMailAt is null)
        {
            var first=books.Min(m=>m.PublishedAt)??now;
            state.NextFanMailAt=(state.FanMailBlocked?now:first)+Content.Interval;
            state.FanMailBlocked=false;updated=true;
        }
        // At most capacity iterations, even after years offline.
        for(int i=0;i<Content.Capacity && state.NextFanMailAt<=now && FanCount<Content.Capacity;i++)
        {
            AddFan(state.NextFanMailAt!.Value);state.NextFanMailAt+=Content.Interval;updated=true;
        }
        if(FanCount>=Content.Capacity){state.NextFanMailAt=null;state.FanMailBlocked=true;}
        return updated;
    }
    public void ReceiveFan()
    {
        if(!CanReceiveFan)return;
        var received=Now;
        if(!AddFan(received))return;
        state.FanMailBlocked=FanCount>=Content.Capacity;
        state.NextFanMailAt=state.FanMailBlocked?null:received+Content.Interval;commit();Changed?.Invoke();
    }
    public void ReceiveUnusual()
    {
        if(!CanReceiveUnusual)return;var received=Now;AddFan(received,true);
        state.FanMailBlocked=FanCount>=Content.Capacity;state.NextFanMailAt=state.FanMailBlocked?null:received+Content.Interval;commit();Changed?.Invoke();
    }
    public void AccelerateFan()
    {
        if(!CanReceiveFan)return;
        var next=Now+EditorialConfig.AcceleratedDelay;
        if(state.NextFanMailAt is null || state.NextFanMailAt>next)state.NextFanMailAt=next;
        state.FanMailBlocked=false;commit();Changed?.Invoke();
    }
    public void ExpireRead()
    {
        foreach(var letter in state.Inbox.Where(l=>l.IsRead))letter.DeleteAt=Now;
        Check();
    }
}
