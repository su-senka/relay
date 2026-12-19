using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments
{
    public class GetPersonalAssignmentsCountsRequest
    {
        public Guid UserGuid { get; set; }
    }
}
