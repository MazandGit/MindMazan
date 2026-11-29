namespace Mazandasht.Core.Domain
{
    /// <summary>Lifecycle state for operational and financial documents.</summary>
    public enum DocumentStatus
    {
        /// <summary>Created but not submitted for review.</summary>
        Draft = 0,
        /// <summary>Submitted and waiting for manager decision.</summary>
        Review = 1,
        /// <summary>Approved by an authorized manager.</summary>
        Approved = 2,
        /// <summary>Rejected by an authorized manager.</summary>
        Rejected = 3,
        /// <summary>Reversed by a compensating document.</summary>
        Reversed = 4
    }
}
