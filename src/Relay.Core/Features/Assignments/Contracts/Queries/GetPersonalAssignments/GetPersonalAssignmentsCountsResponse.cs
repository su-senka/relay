using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments
{
    public class GetPersonalAssignmentsCountsResponse
    {
        public int TotalCount { get; set; }
        public int TotalCompleted { get; set; }
        public int TotalOngoing { get; set; }
        public int TotalOverdue { get; set; }
        public int TotalCanceled { get; set; }
        public int TotalInReview { get; set; }
        public int InformedTotalCount { get; set; }
        public int InformedCompletedCount { get; set; }
        public int InformedOngoingCount { get; set; }
        public int InformedOverdueCount { get; set; }
        public int InformedCanceledCount { get; set; }
        public int InformedInReviewCount { get; set; }
        public int CoworkingTotalCount { get; set; }
        public int CoworkingCompletedCount { get; set; }
        public int CoworkingOngoingCount { get; set; }
        public int CoworkingOverdueCount { get; set; }
        public int CoworkingCanceledCount { get; set; }
        public int CoworkingInReviewCount { get; set; }
        public int ResponsibleTotalCount { get; set; }
        public int ResponsibleCompletedCount { get; set; }
        public int ResponsibleOngoingCount { get; set; }
        public int ResponsibleOverdueCount { get; set; }
        public int ResponsibleCanceledCount { get; set; }
        public int ResponsibleInReviewCount { get; set; }
        public int CreatedTotalCount { get; set; }
        public int CreatedCompletedCount { get; set; }
        public int CreatedOngoingCount { get; set; }
        public int CreatedOverdueCount { get; set; }
        public int CreatedCanceledCount { get; set; }
        public int CreatedInReviewCount { get; set; }
        /// <summary>Tasks whose Responsible (<c>ResponsibleGuid</c>) is the person.</summary>
        public int OwnerTotalCount { get; set; }
        public int OwnerCompletedCount { get; set; }
        public int OwnerOngoingCount { get; set; }
        public int OwnerOverdueCount { get; set; }
        public int OwnerCanceledCount { get; set; }
        public int OwnerInReviewCount { get; set; }
    }
}
