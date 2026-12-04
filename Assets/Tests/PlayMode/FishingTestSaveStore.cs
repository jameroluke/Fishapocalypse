using Fishapocalypse.Fishing;

namespace Fishapocalypse.Tests.PlayMode
{
    // A new instance models a new profile. Reusing it with a new repository models a restart.
    internal sealed class FishingTestSaveStore : IFishingSaveStore
    {
        public string Primary, Backup;
        public bool FailCommit;
        public int CommitAttempts { get; private set; }
        private string lastKnownGood;

        public bool TryReadPrimary(out string snapshot) { snapshot = Primary; return snapshot != null; }
        public bool TryReadBackup(out string snapshot) { snapshot = Backup; return snapshot != null; }
        public void SetLastKnownGood(string snapshot) => lastKnownGood = snapshot;

        public bool TryCommit(string snapshot, out string error)
        {
            CommitAttempts++;
            error = FailCommit ? "Simulated write failure" : string.Empty;
            if (FailCommit) return false;
            if (lastKnownGood != null) Backup = lastKnownGood;
            Primary = lastKnownGood = snapshot;
            return true;
        }
    }
}
