using System;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class DocumentWorkflowTests
    {
        [Test]
        public void ReviewDocumentRequiresManagerApproval()
        {
            Assert.Throws<UnauthorizedAccessException>(() => DocumentWorkflow.Approve(DocumentStatus.Review, false));
            Assert.That(DocumentWorkflow.Approve(DocumentStatus.Review, true), Is.EqualTo(DocumentStatus.Approved));
        }

        [Test]
        public void ApprovedDocumentCannotBeApprovedTwice()
        {
            Assert.Throws<InvalidOperationException>(() => DocumentWorkflow.Approve(DocumentStatus.Approved, true));
        }

        [Test]
        public void RejectRequiresReason()
        {
            Assert.Throws<ArgumentException>(() => DocumentWorkflow.Reject(DocumentStatus.Review, true, ""));
            Assert.That(DocumentWorkflow.Reject(DocumentStatus.Review, true, "مغایرت"), Is.EqualTo(DocumentStatus.Rejected));
        }
    }
}
