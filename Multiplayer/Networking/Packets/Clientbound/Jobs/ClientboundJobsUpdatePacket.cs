using Multiplayer.Components.Networking.Jobs;
using Multiplayer.Components.Networking.World;
using System.Collections.Generic;
using Multiplayer.Networking.Data.Items;
using Multiplayer.Networking.Data.Jobs;

namespace Multiplayer.Networking.Packets.Clientbound.Jobs;
public class ClientboundJobsUpdatePacket
{
    public uint StationNetId { get; set; }
    public JobUpdateStruct[] JobUpdates { get; set; }

    public ClientboundJobsUpdatePacket Clone() => new() { StationNetId = StationNetId, JobUpdates = JobUpdates };

    public static ClientboundJobsUpdatePacket FromNetworkedJobs(uint stationNetID, NetworkedJob[] jobs)
    {
        Multiplayer.Log($"ClientboundJobsUpdatePacket.FromNetworkedJobs({stationNetID}, {jobs.Length})");

        List<JobUpdateStruct> jobData = [];
        foreach (var job in jobs)
        {
            uint validationStationNetId = 0;
            ushort validationItemNetId = 0;
            ItemPositionData itemPositionData = new();

            if (NetworkedStationController.GetFromJobValidator(job.JobValidator, out NetworkedStationController netValidationStation))
                validationStationNetId = netValidationStation.NetId;

            switch (job.Cause)
            {
                case NetworkedJob.DirtyCause.JobOverview:
                    validationItemNetId = job.JobOverview?.NetId ?? 0;
                    itemPositionData = ItemPositionData.FromItem(job.JobOverview);
                    break;
                case NetworkedJob.DirtyCause.JobBooklet:
                    validationItemNetId = job.JobBooklet?.NetId ?? 0;
                    itemPositionData = ItemPositionData.FromItem(job.JobBooklet);
                    break;
                case NetworkedJob.DirtyCause.JobReport:
                    validationItemNetId = job.JobReport?.NetId ?? 0;
                    itemPositionData = ItemPositionData.FromItem(job.JobReport);
                    break;
            }

            JobUpdateStruct data = new()
            {
                JobNetID = job.NetId,
                JobState = job.Job.State,
                StartTime = job.Job.startTime,
                FinishTime = job.Job.finishTime,
                ValidationStationId = validationStationNetId,
                ItemNetID = validationItemNetId,
                ItemPositionData = itemPositionData,
                Cause = job.Cause
            };

            jobData.Add(data);
        }

        return new ClientboundJobsUpdatePacket
        {
            StationNetId = stationNetID,
            JobUpdates = jobData.ToArray()
        };
    }
}
