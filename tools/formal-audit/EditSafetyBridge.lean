-- SPDX-License-Identifier: GPL-3.0-or-later
-- Copyright (C) 2026 Meltype Contributors
import Lean
import EditSafety

open Lean
open EditSafety

namespace EditSafetyBridge

-- Wire format is UTF-16 code units, not Unicode scalar values.
structure WireEdit where
  deleteBefore : Nat
  text : Units
  expect : Option Units
  current : Option Units
  caretBack : Nat
  deriving FromJson, ToJson, BEq, Repr

structure Case where
  id : Nat
  kind : String
  reported : Option Units
  canRemove : Bool
  composing : Bool
  proposed : List WireEdit
  actual : List WireEdit
  deriving FromJson, Repr

def accepts (reported : Option Units) (canRemove composing : Bool)
    (e : WireEdit) : Bool :=
  if e.deleteBefore == 0 then true else
    match reported, e.expect with
    | some before, some expected =>
      expected.length == e.deleteBefore &&
      !(composing && e.current.isNone) &&
      authorized ⟨[], before, [], []⟩
        ⟨expected, e.text, e.current.getD e.text, canRemove, e.caretBack⟩
    | _, _ => false

def verified (reported : Option Units) (canRemove composing : Bool)
    (e : WireEdit) : WireEdit :=
  if accepts reported canRemove composing e then e
  else { e with deleteBefore := 0, text := e.current.getD e.text,
                expect := none, current := none }

-- Each edit is applied before the next, including the caret movement.
-- This follows the TextEdit protocol; it is intentionally not a copy of
-- ImeSession.Verify's implementation of a multi-edit batch.
def advance (reported : Option Units) (e : WireEdit) : Option Units :=
  reported.map fun before =>
    let expected := if e.deleteBefore == 0 then [] else e.expect.getD []
    let d : Doc := ⟨[], before, [], []⟩
    (step d ⟨expected, e.text, e.text, true, e.caretBack⟩).before

def verifyBatch (reported : Option Units) (canRemove composing : Bool) :
    List WireEdit → List WireEdit
  | [] => []
  | e :: es =>
    let out := verified reported canRemove composing e
    out :: verifyBatch (advance reported out) canRemove composing es

theorem no_rewrite_without_read (e : WireEdit) :
    (verified none true false e).deleteBefore = 0 := by
  by_cases h : e.deleteBefore = 0
  · simp [verified, accepts, h]
  · simp [verified, accepts, h]

def expected (c : Case) : List WireEdit :=
  verifyBatch c.reported c.canRemove c.composing c.proposed

def mutationDetected (c : Case) : Bool :=
  match expected c with
  | e :: es => !(expected c == ({e with deleteBefore := e.deleteBefore + 1} :: es))
  | [] => false

def mainImpl (path : String) : IO UInt32 := do
  let lines ← IO.FS.lines path
  let mut singles := 0
  let mut batches := 0
  let mut singleDiff := 0
  let mut batchDiff := 0
  let mut mutations := 0
  for line in lines do
    if line.trimAscii.toString.isEmpty then continue
    let parsed := Json.parse line >>= fun j => (fromJson? j : Except String Case)
    let c ← match parsed with
      | .ok x => pure x
      | .error e => throw (IO.userError e)
    let exp := expected c
    if mutationDetected c then mutations := mutations + 1
    if c.kind == "single" then
      singles := singles + 1
      if exp != c.actual then
        singleDiff := singleDiff + 1
        if singleDiff <= 5 then
          IO.println s!"SINGLE_DIFF id={c.id} expected={repr exp} actual={repr c.actual}"
    else
      batches := batches + 1
      if exp != c.actual then
        batchDiff := batchDiff + 1
        if batchDiff <= 10 then
          IO.println s!"BATCH_DIFF id={c.id} reported={repr c.reported} proposed={repr c.proposed} expected={repr exp} actual={repr c.actual}"
  IO.println s!"lean bridge: singles={singles} singleDiff={singleDiff} batches={batches} batchDiff={batchDiff} mutationDetected={mutations}"
  -- Synthetic multi-edit counterexamples are diagnostic, not established reachable bugs.
  return if singles > 0 && batches > 0 && singleDiff == 0 &&
      mutations == singles + batches then 0 else 1

end EditSafetyBridge

def main (args : List String) : IO UInt32 := do
  match args with
  | [path] => EditSafetyBridge.mainImpl path
  | _ => throw (IO.userError "usage: lean --run EditSafetyBridge.lean cases.jsonl")
