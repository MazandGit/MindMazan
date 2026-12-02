using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    public enum WorkGroupType { Receiving = 1, Warehouse = 2, Sorting = 3, Packaging = 4, FixedAdmin = 5, Transport = 6, Custom = 99 }
    public enum CostAllocationDriver { Tonnage = 1, WorkHours = 2, PersonHours = 3, DirectCost = 4, EqualShare = 5 }

    public sealed class WorkforceAllocation
    {
        public long SourceTicketId { get; set; }
        public string WorkStageCode { get; set; }
        public string WorkGroupCode { get; set; }
        public decimal AllocatedKg { get; set; }
        public int MaleCount { get; set; }
        public int FemaleCount { get; set; }
        public int DurationMinutes { get; set; }
        public int OvertimeMinutes { get; set; }
        public IList<int> WorkerPartyIds { get; set; }
        public IList<int> DriverPartyIds { get; set; }
        public IList<int> VehicleIds { get; set; }

        public void Validate()
        {
            if (SourceTicketId <= 0) throw new ArgumentOutOfRangeException(nameof(SourceTicketId));
            if (string.IsNullOrWhiteSpace(WorkStageCode)) throw new ArgumentException("Work stage is required.");
            if (string.IsNullOrWhiteSpace(WorkGroupCode)) throw new ArgumentException("Work group is required.");
            if (AllocatedKg < 0m) throw new ArgumentOutOfRangeException(nameof(AllocatedKg));
            if (MaleCount < 0 || FemaleCount < 0) throw new ArgumentException("Headcount cannot be negative.");
            if (DurationMinutes < 0 || OvertimeMinutes < 0 || OvertimeMinutes > DurationMinutes)
                throw new ArgumentOutOfRangeException("Invalid work duration/overtime.");
            if (WorkerPartyIds != null && WorkerPartyIds.Any(x => x <= 0))
                throw new ArgumentException("Worker identifiers must be positive.");
            if (DriverPartyIds != null && DriverPartyIds.Any(x => x <= 0))
                throw new ArgumentException("Driver identifiers must be positive.");
            if (VehicleIds != null && VehicleIds.Any(x => x <= 0))
                throw new ArgumentException("Vehicle identifiers must be positive.");
        }
    }

    public sealed class OverheadShare
    {
        public string TargetCode { get; set; }
        public decimal DriverValue { get; set; }
    }

    public sealed class OverheadAllocation
    {
        public string TargetCode { get; set; }
        public long AmountRial { get; set; }
    }

    public static class WorkforceAllocationMath
    {
        public static void ValidateNoOverAllocation(IEnumerable<WorkforceAllocation> allocations,
            IDictionary<long, decimal> sourceKgByTicket)
        {
            if (allocations == null) throw new ArgumentNullException(nameof(allocations));
            if (sourceKgByTicket == null) throw new ArgumentNullException(nameof(sourceKgByTicket));
            var list = allocations.ToList();
            foreach (var item in list) item.Validate();
            var groups = list.GroupBy(x => new { x.SourceTicketId, Stage = (x.WorkStageCode ?? string.Empty).Trim() });
            foreach (var group in groups)
            {
                decimal sourceKg;
                if (!sourceKgByTicket.TryGetValue(group.Key.SourceTicketId, out sourceKg))
                    throw new InvalidOperationException("A source weighbridge ticket is missing.");
                decimal allocated = group.Sum(x => x.AllocatedKg);
                if (allocated > sourceKg)
                    throw new InvalidOperationException("Allocated kilograms exceed the source quantity for stage " + group.Key.Stage + ".");
            }
        }

        public static IList<OverheadAllocation> AllocateOverhead(long totalAmountRial, CostAllocationDriver driver,
            IEnumerable<OverheadShare> shares)
        {
            if (totalAmountRial < 0) throw new ArgumentOutOfRangeException(nameof(totalAmountRial));
            if (shares == null) throw new ArgumentNullException(nameof(shares));
            var items = shares.OrderBy(x => x.TargetCode, StringComparer.Ordinal).ToList();
            if (items.Count == 0)
            {
                if (totalAmountRial == 0) return new List<OverheadAllocation>();
                throw new InvalidOperationException("At least one target is required to allocate overhead.");
            }
            if (items.Any(x => string.IsNullOrWhiteSpace(x.TargetCode) || x.DriverValue < 0m))
                throw new ArgumentException("Invalid overhead share.");
            decimal totalDriver = driver == CostAllocationDriver.EqualShare ? items.Count : items.Sum(x => x.DriverValue);
            if (totalDriver <= 0m)
            {
                if (totalAmountRial != 0)
                    throw new InvalidOperationException("The selected allocation driver has no positive base.");
                return items.Select(x => new OverheadAllocation { TargetCode = x.TargetCode, AmountRial = 0L }).ToList();
            }

            var raw = items.Select(x => new {
                x.TargetCode,
                Exact = totalAmountRial == 0 ? 0m :
                    (decimal)totalAmountRial * (driver == CostAllocationDriver.EqualShare ? 1m : x.DriverValue) / totalDriver
            }).ToList();
            var floors = raw.Select(x => new {
                x.TargetCode,
                Amount = (long)Math.Floor(x.Exact),
                Fraction = x.Exact - Math.Floor(x.Exact)
            }).ToList();
            long remainder = totalAmountRial - floors.Sum(x => x.Amount);
            var bonus = new HashSet<string>(floors.OrderByDescending(x => x.Fraction)
                .ThenBy(x => x.TargetCode, StringComparer.Ordinal)
                .Take((int)remainder).Select(x => x.TargetCode), StringComparer.Ordinal);
            return floors.Select(x => new OverheadAllocation {
                TargetCode = x.TargetCode,
                AmountRial = x.Amount + (bonus.Contains(x.TargetCode) ? 1L : 0L)
            }).ToList();
        }

        public static void EnsureDayEditable(bool hasPermission, bool isLocked, string unlockReason)
        {
            if (!hasPermission) throw new UnauthorizedAccessException("You do not have permission to edit this workday.");
            if (isLocked && string.IsNullOrWhiteSpace(unlockReason))
                throw new InvalidOperationException("A reason is required to reopen a locked workday.");
        }
    }
}