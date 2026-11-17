using DV.ThingTypes;
using HarmonyLib;
using Multiplayer.Components.Networking;
using Multiplayer.Components.Networking.Jobs;
using Multiplayer.Components.Networking.World;
using Multiplayer.Networking.Data.Jobs;
using System.Collections;
using System.Linq;

namespace Multiplayer.Patches.Jobs;

[HarmonyPatch(typeof(JobValidator))]
public static class JobValidator_Patch
{
    private const float TIME_OUT = 10f;

    [HarmonyPatch(nameof(JobValidator.Start))]
    [HarmonyPostfix]
    private static void Start(JobValidator __instance)
    {
        //Multiplayer.Log($"JobValidator Awake!");
        NetworkedStationController.QueueJobValidator(__instance);
    }


    [HarmonyPatch(nameof(JobValidator.ProcessJobOverview))]
    [HarmonyPrefix]
    private static bool ProcessJobOverview(JobValidator __instance, JobOverview jobOverview)
    {

        if (__instance.bookletPrinter.IsOnCooldown || jobOverview?.job?.State == null)
        {
            __instance.bookletPrinter.PlayErrorSound();
            return false;
        }

        if (!NetworkedJob.TryGetFromJob(jobOverview.job, out NetworkedJob networkedJob) || jobOverview.job.State != JobState.Available)
        {
            Multiplayer.LogWarning($"Processing JobOverview {jobOverview.job.ID} {(networkedJob == null ? "NetworkedJob not found!, " : "")}Job state: {jobOverview.job.State}", true);
            __instance.bookletPrinter.PlayErrorSound();
            jobOverview.DestroyJobOverview();
            return false;
        }

        if (NetworkLifecycle.Instance.IsHost())
        {
            NetworkLifecycle.Instance.Server.Log($"Processing JobOverview {jobOverview?.job?.ID}");
            networkedJob.JobValidator = __instance;
            return true;
        }

        if (!networkedJob.ValidatorRequestSent)
            SendValidationRequest(__instance, networkedJob, ValidationType.JobOverview);

        return false;
    }


    [HarmonyPatch(nameof(JobValidator.ValidateJob))]
    [HarmonyPrefix]
    private static bool ValidateJob_Prefix(JobValidator __instance, JobBooklet jobBooklet)
    {
        if (__instance.bookletPrinter.IsOnCooldown || jobBooklet?.job?.State == null)
        {
            __instance.bookletPrinter.PlayErrorSound();
            return false;
        }

        NetworkedJob networkedJob = null;
        if (jobBooklet.job.State != JobState.InProgress || !NetworkedJob.TryGetFromJob(jobBooklet.job, out networkedJob) || networkedJob == null)
        {
            NetworkLifecycle.Instance.Client.LogWarning($"Validating Job {jobBooklet.job.ID} {(networkedJob == null ? "NetworkedJob not found!, " : "")}Job state: {jobBooklet.job.State}");
            __instance.bookletPrinter.PlayErrorSound();
            jobBooklet.DestroyJobBooklet();
            return false;
        }

        if (NetworkLifecycle.Instance.IsHost())
        {
            NetworkLifecycle.Instance.Server.Log($"Validating Job {jobBooklet.job.ID}");
            networkedJob.JobValidator = __instance;
            return true;
        }

        if (!networkedJob.ValidatorRequestSent)
            SendValidationRequest(__instance, networkedJob, ValidationType.JobBooklet);

        return false;
    }

    private static void SendValidationRequest(JobValidator validator, NetworkedJob netJob, ValidationType type)
    {
        //find the current station we're at
        if (NetworkedStationController.GetFromJobValidator(validator, out NetworkedStationController networkedStation))
        {
            //Set initial job state parameters
            netJob.ValidatorRequestSent = true;
            netJob.ValidatorResponseReceived = false;
            netJob.ValidationAccepted = false;
            netJob.JobValidator = validator;
            netJob.ValidationType = type;

            NetworkLifecycle.Instance.Client.SendJobValidateRequest(netJob, networkedStation);
            CoroutineManager.Instance.StartCoroutine(ValidationNoResponseClear(netJob));
        }
        else
        {
            NetworkLifecycle.Instance.Client.LogError($"Failed to validate {type} for {netJob?.Job?.ID}. NetworkedStation not found!");
            validator.bookletPrinter.PlayErrorSound();
        }
    }

    private static IEnumerator ValidationNoResponseClear(NetworkedJob netJob)
    {
        yield return NetworkedTask.AwaitConditionOrTimeout(() => netJob?.ValidatorResponseReceived == true, TIME_OUT, 0.1f, () =>
        {
            if (netJob == null) return;
            netJob.ValidatorRequestSent = false;
            CoroutineManager.Instance.StartCoroutine(NetworkedStationController.BeepMultiple(netJob.JobValidator, 3));
        });
    }

    [HarmonyPatch(nameof(JobValidator.SummonAllActiveJobBooklets))]
    [HarmonyPrefix]
    public static void SummonAllActiveJobBooklets_Prefix(JobValidator __instance)
    {
        if (!NetworkLifecycle.Instance.IsHost() && NetworkedStationController.GetFromJobValidator(__instance, out var nsc))
        {
            nsc.RequestAdditionalJobs(false);
            NetworkedStationController.RequestSpecificJobs(nsc.NetworkedJobs.Where(nj => (nj.Job.State == JobState.Available && nj.JobOverview == null) || (nj.Job.State == JobState.InProgress && nj.JobBooklet == null)).Select(nj => nj.NetId), nsc);
        }
    }
}
