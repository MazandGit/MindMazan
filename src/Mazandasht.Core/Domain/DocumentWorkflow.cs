using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Enforces the manager approval gate for operational documents.</summary>
    public static class DocumentWorkflow
    {
        public static DocumentStatus Approve(DocumentStatus current, bool isManager)
        {
            if (!isManager) throw new UnauthorizedAccessException("Only a manager can approve a document.");
            if (current != DocumentStatus.Review)
                throw new InvalidOperationException("Only a REVIEW document can be approved.");
            return DocumentStatus.Approved;
        }

        public static DocumentStatus Reject(DocumentStatus current, bool isManager, string reason)
        {
            if (!isManager) throw new UnauthorizedAccessException("Only a manager can reject a document.");
            if (current != DocumentStatus.Review)
                throw new InvalidOperationException("Only a REVIEW document can be rejected.");
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A rejection reason is required.", nameof(reason));
            return DocumentStatus.Rejected;
        }

        public static bool HasPostingEffect(DocumentStatus status)
        {
            return status == DocumentStatus.Approved;
        }
    }
}
