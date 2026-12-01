# Batch reachability audit (stage 8)

Target: `3eff29fac444bcdec14b682954cc6f0ed0a2dc4f` (Core includes n fix; base upstream 8c0853ba).

## Static paths

- `CompositionOutput.Add` appends to the per-event list and resets PendingDelete. Commit and ReplaceBackward call Add; DeleteHeld only accumulates PendingDelete; Result emits a deletion-only edit if PendingDelete remains. Begin clears the list. RawBefore and ImeSession.Verify do not apply CaretBack when folding commits.
- `CompositionCommit.CommitText` emits exactly one Add (ReplaceBackward or Commit), followed by a single MoveCaretBackward(1) only for a bracket pair. Reconversion Commit emits one Add directly. ThroughSelectedClause concatenates chosen clauses and starts remaining preedit, not one edit per clause. CommitProtected/CommitPrediction delegate to CommitText.
- `ImeSession.HandleKey` returns one result from each branch; Snippet emits a singleton directly. Mode selection, CommitRequested, CommittedByApp, candidate selection, refresh and caret events are separate responses. ImeSession.Verify and WithPaste transform edits without adding them.
- `CompositionController.Press` is the interesting composite path: Tick can call DeleteHeld (pending, not Add), Handle can commit, and when releaseFollows=false HandleRelease is called before Result. A pending deletion is fused into the next Add or emitted by Result; it is not itself a first Add. In kana layout paths, HandleRelease uses either ApplyKanaStroke or thumb tap; KanaLayoutEngine.Up returns mutually exclusive stroke/thumb tap. HandleKanaLayout consumes a stroke and CommitBeforeTyping may commit once before new input; the release path must still be checked, particularly immediate key release.
- Android CoreInputAdapter.apply (lines 90–110 at pin) loops commits, deletes by length, inserts text and moves caret after each. Thus the synthetic mismatch is relevant to its protocol if such a batch is generated. Actual platform delivery is not tested here.

## Experiment

Instrument the real private Verify at its entry, in CI only, before it changes or rejects edits. Count invocations, nonempty responses, deletes, caret moves, multi-edit batches, and batches containing a deletion after a preceding caret move. Capture the raw producer inventory with git grep. Run all 1118 tracked tests with the instrumentation, then 4096 fresh-field event sequences across QWERTY/SKY/all six kana layouts, live conversion, immediate/explicit releases, continue-after-conversion, bracket/word seeds and 8 targeted tails. A synthetic 4222-vector positive control must detect 126 raw batches including 60 with deletion after earlier caret movement. The explicit direct classifier in the targeted harness forces undecided until final, to exercise timeout transition; it is not a claim about normal dictionary reachability. Synthetic app behavior and synchronous fake converter; no OS execution. Counts from the baseline suite reflect test events, not user typing prevalence.

A zero observation does not prove global unreachability; the static call-path argument and instrumentation results must be evaluated together. Do not modify the product to fix hypothetical unreachable input. No new actual bug classification until a reachable witness is found.
