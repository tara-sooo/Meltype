# Meltype formal audit — initial executable pilot

Target: `8c0853ba41efbde569875edb37ba7043893502d0` (1.8.0-pre.2). Audit-only files; upstream application source untouched. No upstream issue/PR or external service interaction. Use synthetic local data.

## Run
- From repository root: `node tools/formal-audit/explore.mjs` (Node 18+; no dependencies).
- TLC: `cd tools/formal-audit && java -cp /absolute/path/tla2tools.jar tlc2.TLC -config HostSessions.cfg HostSessions.tla`. TLC has not been run in the authoring environment.
- Z3: `z3 tools/formal-audit/overflow.smt2`. Expected SAT; 0x7fffffffffffffff + 1 becomes 0x8000000000000000 in signed 64-bit arithmetic.
- C# replay: in a disposable checkout, copy `tools/formal-audit/replay/FormalAuditKeyCounterTests.cs` to `src/Meltype.Core.Tests/`, then run `dotnet run --project src/Meltype.Core.Tests -- FormalAuditKeyCounterTests`. .NET 10 SDK required; not executed here. These are deliberately hypothesis-testing assertions, potentially failing. Do not install IME or use real personal data. For baseline: `dotnet run --project src/Meltype.Core.Tests -- KeySequenceFuzzTests`, and separately `BackgroundConversionTests`.

## Sources and mapping
- src/Meltype.Core/Ime/ImeHost.cs: Respond lines 108–140, CloseAll 91–99. Host model tracks the set of existing sessions only. Valid version, active field, frontend composing flag, and event class are abstract inputs. Create class = KeyPressed, ModeToggleRequested, JapaneseModeSelected, AlphanumericModeSelected. Destroy = InstanceDestroyed. Capacity is 16 in implementation; pilot uses 3 IDs and cap 2 to exercise the boundary. No claim about full frontend reachability, composition, concurrency, or privacy.
- src/Meltype.Core/Input/KeyCounter.cs: Import, Add, ImportLine, NormalizeKeyName (around 231–363). The regex is copied from this fixed commit; JS checks ASCII inputs only. KeyCounter.Add uses signed long addition. The SMT witness tests arithmetic, not execution of C#.
- src/Meltype.Core.Tests/KeyCounterTests.cs, KeySequenceFuzzTests.cs and BackgroundConversionTests.cs provide existing patterns. The runner is an executable .NET 10 project, not xUnit.

## First results
`initial-results.json` is the actual JS execution output: all reachable session-set states in the reduced abstraction explored, and three deliberately injected guard faults detected. These are artificial calibration faults, NOT historical Meltype bugs. The model guards and independent edge checks are separate functions, but both are manual abstractions.
Bare grouped totals have ambiguous syntax with numeric-key CSV (e.g. 1,234); regex grouping shows why. Explicit Total= is a control. This is a grammar/intent candidate, not a proven universal import failure.
Overflow witness is a boundary candidate requiring real C# replay. It is not P0. No new P0 confirmed.

## Next increments
1. Run original tests and replay with .NET 10 in an isolated environment.
2. Model ImeSession + composition state with cancellation, focus and delayed result interleavings; map each transition to a pinned source location. Reuse deterministic converter controls in BackgroundConversionTests; compare actual observable effects.
3. Validate against actual historical fix pairs from Issue #2320 and other resolved reports, then expand with coverage-guided stateful exploration. Do not equate model traces with confirmed implementation failures.
4. Add a JSON-to-C# event replay adapter for reachable multi-session traces after inspecting the frontend protocol and test fixture. Current replay is handwritten for KeyCounter, not a general generator.

## Stage 2: multiple sessions and delayed conversion
- Initial Actions run 46492221040: baseline 1114/1114; overflow and bare grouped-total diagnostic failed as predicted, explicit grouped total passed. https://github.com/tara-sooo/Meltype/actions/runs/46492221040/job/142107545870
- AsyncSessions.tla is an **abstract specification**, not a translation of the converter implementation. Two fields, three generations each, at most one outstanding request per field. End invalidates display; delayed delivery may update the live generation only. NoStale invariant and deliberately weakened mutant. Actual ConversionFinished is a notification without an explicit generation payload; production cache semantics must be audited separately.
- FormalAuditSessionTests.cs uses ImeHost directly, with test fixtures patterned on TestSession and BackgroundConversionTests. The actual cap (16), invalid version, composing-without-session, destruction, and CloseAll are checked. Differential fuzz compares a multiplexed host against independent hosts, with shared learning stores disabled and fixed time. 256 x 24 = 6144 scheduled events per side, stopping on first mismatch and greedily shrinking the trace; a mismatch is a candidate, not automatically a defect. No OS frontend semantics are claimed.
- Delayed conversion test uses the existing controlled background converter, two distinct readings, and a destroyed field; checks no stale view/commit and eventual live answer. It is an integration scenario with synthetic data, not exhaustive thread scheduling.
- Run CI via push to formal-audit. Expected key-counter test failures are retained as evidence; the overall core job may be red even when all new checks pass. Inspect named steps separately. No app source changes.

## Stage 3: learning privacy
- Stage 2 Actions: original tests 1114/1114; all three new session tests passed including 256 x 24 differential sequences. Async model 625 distinct states; mutant found a 5-event counterexample. https://github.com/tara-sooo/Meltype/actions/runs/46493994485
- PrivateLearning.tla models a sticky privacy label over the lifetime of a single composition. Source anchors: ImeSession.Handle, CompositionLifecycle.SetPrivate/Begin/Learning, CompositionCommit.LearnClauses/RememberPhrase. It is a small specification, not C# equivalence proof. The mutation deliberately drops the sticky flag from the learning guard.
- FormalAuditLearningTests uses synthetic inputs, in-memory learning stores, the existing TestSession and candidate-selection fixture from SessionFacadeTests.PrivateField_RemembersNothing. Positive public control; private commit; trait change during composition; paired private inputs followed by identical public input. Snapshot compares semantic conversion/phrase/language records (timestamps excluded; phrase usage counts not exposed by Entries). No real secrets, file persistence, logs, network, OS-specific frontend behavior or full information-flow proof. A trait-change trace is synthetic and frontend reachability requires separate analysis.
- CI runs these tests separately; initial two counter tests still intentionally fail. No implementation change. Do not interpret passing test cases as proof of comprehensive privacy.

## Stage 4: recovery faults and historical calibration
- Stage 3 privacy C# tests all passed; repaired mutation model detected Change(TRUE) → Start → Change(FALSE) → Commit (normal model 10 distinct states).
- RestoreRetry.tla models two files, separate recovery copy and replacement operations, interruption before completion, and one retry. Strong proposed requirement: all pre-operation data remains in current or recovery files across retry. The current-shaped model overwrites each recovery file; safe comparison preserves the first copy for this operation. This is not a full filesystem transaction model.
- Persistence tests use only temporary synthetic files. A directory at the second target's .tmp path induces deterministic write failure. Tests distinguish atomic single-file write, partial restore with recovery still intact, retry losing the initial recovery copy, and SnippetStore.Set returning true despite an unsuccessful disk write (durable-success interpretation, not documented return semantics).
- Historical issue #2272: https://github.com/yksr-melt/Meltype/issues/2272; actual fix commit d83db48f78fc9432571de9d8b4a70c60b0abb14b and its parent 22b8b7a6890203c1bd8768923966095bf77476b3. Windows runner, FileShare.None, assert actual read denied, compare retained entry during failure and automatic refresh after releasing lock. Expected before fail and after pass; a fixture/setup failure does not count. No upstream writes.
- Historical tests are copied into the isolated historical checkout only. No app implementation changes. Lean and large-scale state-guided fuzzing remain separate future work.
