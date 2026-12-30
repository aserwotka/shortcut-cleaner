namespace ShortcutCleaner
{
    internal enum Verdict
    {
        /// <summary>The target exists. Never shown to the user.</summary>
        Working,

        /// <summary>The target is certainly gone.</summary>
        Broken,

        /// <summary>The target could not be found, but it may only be temporarily unavailable.</summary>
        Uncertain
    }

    internal enum Reason
    {
        None,
        TargetMissing,
        GameNotInstalled,
        GameFilesMissing,
        GameUnverifiable,
        LauncherMissing,
        NoHandler,
        StoreAppMissing,
        ProductNotInstalled,
        DriveUnavailable,
        RemovableDrive,
        Damaged,
        NoTarget,
        Unreadable
    }

    internal sealed class CheckResult
    {
        public static readonly CheckResult Working = new CheckResult(Verdict.Working, Reason.None);

        private CheckResult(Verdict verdict, Reason reason, string detail = null)
        {
            Verdict = verdict;
            Reason = reason;
            Detail = detail;
        }

        public Verdict Verdict { get; }

        public Reason Reason { get; }

        /// <summary>Optional name of the launcher or protocol the reason refers to.</summary>
        public string Detail { get; }

        public static CheckResult Broken(Reason reason, string detail = null)
        {
            return new CheckResult(Verdict.Broken, reason, detail);
        }

        public static CheckResult Uncertain(Reason reason, string detail = null)
        {
            return new CheckResult(Verdict.Uncertain, reason, detail);
        }
    }
}
