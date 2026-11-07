# Development component verification — 2026-11-07

Candidate application/library sources: ea21a17483a252a3ab396b180ecc6a9651663c68.
Later CI helper corrections: b8559e9 /755a32b; no application assertion/guard bypass.
Environment: Windows11Pro build26300x64, standard token, local SDK10.0.403,
runtime10.0.14. This is NOT elevated/service/installer/release acceptance.

Sequential command: `./.dotnet/dotnet.exe test --solution NetWatch.slnx --configuration Release --no-restore`.
Passed179, Failed0, Skipped0. Locked audited restore and whitespace verification exited0.
Separate sequential folder publish and Test-InstalledLayout.ps1 exited0:450files,
runtime10.0.14,SQLite3.53.3,WPFpixel000000FF,observed app-local modules,no bundle extraction.
Do not run publish concurrently with tests in the same bin/obj directories.

| Requirement | Evidence |
| --- | --- |
| Persist only eligible IP jobs after current consent | DefaultAndStaleConsent_CannotCreateWork; RestoredNonPublicIndicator_IsRejectedWithoutAClaim |
| Finite queue/dedup/manual priority/original expiry | CapacityAndDedup_AreGlobalAndDoNotEvictExistingWork; ConcurrentEnqueue_EnforcesCapacityAtomically; ManualPriority_DoesNotAlterOriginalExpiry |
| Restart and bounded recovery | ConsentAndJobs_SurviveRestartWithoutImplicitOtherProviderConsent; ClaimLease_RecoversAfterCrashAndOldTicketCannotAcknowledgeNewAttempt; RetryBackoff_AndMaximumAttemptsBoundOfflineRecovery |
| Revocation cancels live leases and removes queued work | Revocation_CancelsInflightPurgesQueuedAndRejectsOldCompletion; ThrowingCancellationCallback_DoesNotLeaveOtherProviderLeasesActive |
| Provider cooldown/authentication/credential generation | RateLimit_PersistsProviderCooldownWithoutBlockingOtherProviders; ExpiryDuringInflightRequest_StillRecordsProviderFailure; DelayedOldCredentialFailure_DoesNotRejectReplacementKey |
| Sanitized bounded fake-provider handling | ProviderSchemas_PreserveIndependentFindings; Redirect_IsNotFollowedOrReflectedInSafeError; TruncatedResponseBody_ReturnsSanitizedUnavailableInsteadOfFaulting |
| Real process creation time, no later-lifetime attribution | OwnProcess_UsesRealCreationFileTimeNotLookupTime; ObservationBeforeProcessCreation_CannotBeAttributedToReusedPid; FutureObservation_CannotEstablishLifetimeEvidence |
| Consistent bounded backup, writes not held for complete copy | OnlineBackup_ContainsCommittedWalDataAndLeavesSourceUsable; IncrementalBackup_AllowsAppendBetweenStepsAndHonorsCancellation; MisreportedBatchCount_CannotBypassBoundOrAdvanceCursor |
| Actual local same-user pipe exchange/token policy | LocalOnlyPipe_AuthenticatesRealOwnerAndTransfersBoundedFrame; PrimaryToken_CannotStandInForConnectedImpersonatedPeer |
| Unsafe privileged artifact is refused | Launcher_RejectsElevatedContextBeforeStartingArtifact; UnverifiedPrivilegedRole_IsRefused |

These are exact representative names, not a coverage percentage or assertion
that every project requirement has passed. Full pending acceptance is in
TEST_MATRIX.md and RELEASE_CHECKLIST.md. No real reputation API request, captured
domain upload, installed ETW/service/UI, multi-account ACL/firewall/upgrade,
fresh Windows11 deployment, Authenticode or performance/soak proof is claimed.

Independent reviews found two earlier storage Important issues and four later
consent/provider scheduling Important issues; all six had observed failing
regressions before fixes, followed by a green full suite. Deferred minors:
protocol/state consistency validation; deterministic native retry/error cases;
outbound serialization allocation-before-limit. See DELIVERY_PROGRESS.md for
review scope, excluded behavior, security rulings and all failed/retried runs.

GitHub initial runs42356479394 and42356664205 failed before tests (native command
length, then inherited inaccessible TEMP). Third run42356813253 passed ALL179
tests with0failed/0skipped under a genuine standard token, plus build/format/
locked restore, then failed publish because a fresh cache lacked SCD runtime
packs. Exact publish-profile locked restore is now explicit, and published
payload smoke runs under a second genuine standard token before artifact
upload. Overall CI/artifact success still requires the next actual hosted run.
Development artifacts are unsigned feasibility payloads, not a usable monitor or setup.
