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
payload smoke runs under a second genuine standard token before artifact upload.

## Actual successful GitHub candidate

Run [42357019080](https://github.com/nurlan-asadov/NetWatch/actions/runs/42357019080)
completed SUCCESS for exact commit bbd2bee607879f815d491030ca05581dad9650c4.
Read back job128357216936 and logs: build/format/both locked restores passed;
179passed,0failed,0skipped under genuine standard token; SCDpublish passed;
published WPF/SQLite smoke passed under a second standard token; artifact upload passed.
Hosted OS is windows-2025 (Windows Server), not target local elevated Windows11.

Published452files include450payload files plus development warning and SHA256SUMS.
Actual runtime10.0.14,SQLite3.53.3,WPFpixel000000FF,IsElevatedfalse,
BundleExtractionUsedfalse. Hosted EXE SHA256:
`addb9c48276a87311e8d94e6bf0692f68913d8f72b2010d0d85e96d2674517f5`.

Artifact: [NetWatch-unsigned-development-win-x64](https://github.com/nurlan-asadov/NetWatch/actions/runs/42357019080/artifacts/13568465400),
72456822bytes, GitHub archive digest
`sha256:1d33c2138ae5ad7e588aed92b54f2698cd6e49fb4ed9ba442c3192c605a090ac`.
Retention7days; private-repository login is required and this link will expire.
The archive digest and EXE digest identify different objects, not signatures.
Development artifacts are unsigned feasibility payloads, not a usable monitor or setup.
