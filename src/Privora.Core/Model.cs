using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace Privora.Core
{
    public enum IncidentType
    {
        IntimateImageNonConsensual = 0,
        FakeOrManipulatedImage = 1,
        ImpersonationProfile = 2,
        PhotoReusedWithoutPermission = 3,
        HarassmentOrThreat = 4,
        PersonalDataExposure = 5,
        Other = 99
    }

    public enum IncidentStatus
    {
        Open = 0,
        InProgress = 1,
        WaitingResponse = 2,
        Resolved = 3,
        Closed = 4
    }

    public enum TimelineKind
    {
        Note = 0,
        Communication = 1,
        Notification = 2,
        Report = 3,
        Other = 9
    }

    public enum RequestStatus
    {
        Draft = 0,
        Submitted = 1,
        Acknowledged = 2,
        Removed = 3,
        Refused = 4,
        NoResponse = 5
    }

    [DataContract]
    public sealed class AppData
    {
        public const int CurrentSchema = 1;

        [DataMember(Order = 1)] public int SchemaVersion { get; set; }
        [DataMember(Order = 2)] public AppSettings Settings { get; set; }
        [DataMember(Order = 3)] public List<Incident> Incidents { get; set; }

        public AppData()
        {
            SchemaVersion = CurrentSchema;
            Settings = new AppSettings();
            Incidents = new List<Incident>();
        }

        /// <summary>Repairs nulls left by deserialization of older/partial files.</summary>
        public void Normalize()
        {
            if (Settings == null) Settings = new AppSettings();
            if (Incidents == null) Incidents = new List<Incident>();
            Incidents.RemoveAll(delegate(Incident i) { return i == null; });
            foreach (var i in Incidents) i.Normalize();
        }

        public Incident Find(string id)
        {
            return Incidents.Find(delegate(Incident i) { return i.Id == id; });
        }
    }

    [DataContract]
    public sealed class AppSettings
    {
        [DataMember(Order = 1)] public bool OnboardingCompleted { get; set; }
        [DataMember(Order = 2)] public int UpcomingDeadlineDays { get; set; }
        // Etapa 6. "Off" (not "On") so that files saved before this version, which lack the member, keep reminders on.
        [DataMember(Order = 3)] public bool RemindersOff { get; set; }
        [DataMember(Order = 4)] public DateTime? LastReminderOn { get; set; }

        public AppSettings() { UpcomingDeadlineDays = 7; }
    }

    [DataContract]
    public sealed class Incident
    {
        [DataMember(Order = 1)] public string Id { get; set; }
        [DataMember(Order = 2)] public string Title { get; set; }
        [DataMember(Order = 3)] public IncidentType Type { get; set; }
        [DataMember(Order = 4)] public string Platform { get; set; }
        [DataMember(Order = 5)] public DateTime CreatedUtc { get; set; }
        [DataMember(Order = 6)] public DateTime UpdatedUtc { get; set; }
        [DataMember(Order = 7)] public DateTime? DiscoveredOn { get; set; }
        [DataMember(Order = 8)] public string Description { get; set; }
        [DataMember(Order = 9)] public IncidentStatus Status { get; set; }
        [DataMember(Order = 10)] public List<string> Links { get; set; }
        [DataMember(Order = 11)] public List<TimelineEntry> Timeline { get; set; }
        [DataMember(Order = 12)] public List<RemovalRequest> Requests { get; set; }
        [DataMember(Order = 13)] public List<EvidenceRef> Evidence { get; set; }
        // Phase A (ADR-0008/0013). Optional: cases saved before this version load with null and are normalized.
        [DataMember(Order = 14)] public ProtectionProfile Protection { get; set; }
        [DataMember(Order = 15)] public List<MatchRecord> Matches { get; set; }
        // ADR-0014: addresses imported from the helper. Third-party results, not checked by the person: kept apart from
        // Links, never used in notice templates, moved to Links only by "Conferi".
        [DataMember(Order = 16)] public List<string> UncheckedLinks { get; set; }

        public Incident()
        {
            Id = Ids.New();
            Title = "";
            Platform = "";
            Description = "";
            CreatedUtc = DateTime.UtcNow;
            UpdatedUtc = CreatedUtc;
            Links = new List<string>();
            Timeline = new List<TimelineEntry>();
            Requests = new List<RemovalRequest>();
            Evidence = new List<EvidenceRef>();
            Matches = new List<MatchRecord>();
            UncheckedLinks = new List<string>();
        }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(Id)) Id = Ids.New();
            if (Title == null) Title = "";
            if (Platform == null) Platform = "";
            if (Description == null) Description = "";
            if (Links == null) Links = new List<string>();
            if (Timeline == null) Timeline = new List<TimelineEntry>();
            if (Requests == null) Requests = new List<RemovalRequest>();
            if (Evidence == null) Evidence = new List<EvidenceRef>();
            if (Matches == null) Matches = new List<MatchRecord>();
            if (UncheckedLinks == null) UncheckedLinks = new List<string>();
            UncheckedLinks.RemoveAll(delegate(string s) { return string.IsNullOrWhiteSpace(s); });
            Matches.RemoveAll(delegate(MatchRecord m) { return m == null; });
            foreach (var m in Matches) m.Normalize();
            if (Protection != null) Protection.Normalize();
            Links.RemoveAll(delegate(string s) { return string.IsNullOrWhiteSpace(s); });
            Timeline.RemoveAll(delegate(TimelineEntry t) { return t == null; });
            Requests.RemoveAll(delegate(RemovalRequest r) { return r == null; });
            Evidence.RemoveAll(delegate(EvidenceRef e) { return e == null; });
            foreach (var r in Requests) if (string.IsNullOrEmpty(r.Id)) r.Id = Ids.New();
        }

        public void Touch() { UpdatedUtc = DateTime.UtcNow; }

        public bool IsActive
        {
            get { return Status != IncidentStatus.Resolved && Status != IncidentStatus.Closed; }
        }
    }

    [DataContract]
    public sealed class TimelineEntry
    {
        [DataMember(Order = 1)] public string Id { get; set; }
        [DataMember(Order = 2)] public DateTime Date { get; set; }
        [DataMember(Order = 3)] public TimelineKind Kind { get; set; }
        [DataMember(Order = 4)] public string Text { get; set; }

        public TimelineEntry() { Id = Ids.New(); Date = DateTime.Today; Text = ""; }
    }

    [DataContract]
    public sealed class RemovalRequest
    {
        [DataMember(Order = 1)] public string Id { get; set; }
        [DataMember(Order = 2)] public string Channel { get; set; }
        [DataMember(Order = 3)] public DateTime? SubmittedOn { get; set; }
        [DataMember(Order = 4)] public string Protocol { get; set; }
        [DataMember(Order = 5)] public DateTime? DueOn { get; set; }
        [DataMember(Order = 6)] public RequestStatus Status { get; set; }
        [DataMember(Order = 7)] public string Notes { get; set; }

        public RemovalRequest() { Id = Ids.New(); Channel = ""; Protocol = ""; Notes = ""; }

        public bool IsPending
        {
            get { return Status == RequestStatus.Draft || Status == RequestStatus.Submitted || Status == RequestStatus.Acknowledged || Status == RequestStatus.NoResponse; }
        }
    }

    [DataContract]
    public sealed class EvidenceRef
    {
        [DataMember(Order = 1)] public string Id { get; set; }
        [DataMember(Order = 2)] public string FileName { get; set; }
        [DataMember(Order = 3)] public string FullPath { get; set; }
        [DataMember(Order = 4)] public long SizeBytes { get; set; }
        [DataMember(Order = 5)] public string Sha256 { get; set; }
        [DataMember(Order = 6)] public DateTime RegisteredUtc { get; set; }
        [DataMember(Order = 7)] public DateTime FileLastWriteUtc { get; set; }
        [DataMember(Order = 8)] public string Note { get; set; }

        public EvidenceRef() { Id = Ids.New(); FileName = ""; FullPath = ""; Sha256 = ""; Note = ""; RegisteredUtc = DateTime.UtcNow; }
    }

    /// <summary>Field limits checked before saving; the UI never truncates silently.</summary>
    public static class Limits
    {
        public const int TitleMax = 200;

        /// <summary>Returns null when valid, otherwise a plain-language message.</summary>
        public static string ValidateTitle(string title)
        {
            string t = (title ?? "").Trim();
            if (t.Length == 0) return "Dê um nome ao caso.";
            if (t.Length > TitleMax)
                return "O nome do caso tem " + t.Length + " caracteres. O limite é " + TitleMax + ". Encurte o nome e tente de novo.";
            return null;
        }
    }

    public static class Ids
    {
        public static string New() { return Guid.NewGuid().ToString("N"); }
    }
}
