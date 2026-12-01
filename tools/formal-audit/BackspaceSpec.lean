-- SPDX-License-Identifier: GPL-3.0-or-later
-- Copyright (C) 2026 Meltype Contributors
import Lean

open Lean
namespace BackspaceSpec

-- Raw key identities, not displayed Unicode characters. The left stack is
-- nearest-to-caret first. Width is supplied by the reading-unit policy:
-- one for a pending consonant/English key, or the width of a complete mora.
structure Input where
  leftRev : List Nat
  right : List Nat
  selecting : Bool
  deriving FromJson, BEq, DecidableEq, Repr

def back (s : Input) (width : Nat) : Input :=
  if s.selecting then { s with selecting := false }
  else { s with leftRev := s.leftRev.drop (max 1 width) }

def rank (s : Input) : Nat :=
  s.leftRev.length + (if s.selecting then 1 else 0)

theorem right_preserved (s : Input) (w : Nat) :
    (back s w).right = s.right := by
  cases h : s.selecting <;> simp [back, h]

theorem cancel_preserves_keys (s : Input) (w : Nat)
    (h : s.selecting = true) :
    (back s w).leftRev = s.leftRev ∧ (back s w).selecting = false := by
  simp [back, h]

theorem no_resurrection (s : Input) (w : Nat)
    (h : s.selecting = false) :
    (back s w).leftRev = s.leftRev.drop (max 1 w) := by
  simp [back, h]

theorem progress (s : Input) (w : Nat) (h : rank s > 0) :
    rank (back s w) < rank s := by
  cases hs : s.selecting <;> simp [back, rank, hs, List.length_drop] at * <;> omega

theorem empty_stays_empty (s : Input) (w : Nat)
    (h : s.leftRev = []) (hs : s.selecting = false) :
    back s w = s := by
  cases s
  simp_all [back]

def run (s : Input) : List Nat → Input
  | [] => s
  | w :: ws => run (back s w) ws

theorem run_right_preserved (s : Input) (ws : List Nat) :
    (run s ws).right = s.right := by
  induction ws generalizing s with
  | nil => rfl
  | cons w ws ih =>
    exact (ih (back s w)).trans (right_preserved s w)

-- A finite rank decreases at each Backspace that has work to do.
-- This proves progress for the specification, not for the C# implementation.
example : (back ⟨[97,104,117,111,121,107], [], false⟩ 2).leftRev
    = [117,111,121,107] := by decide
example : back ⟨[1,2], [3,4], true⟩ 2 = ⟨[1,2], [3,4], false⟩ := by decide
example : back ⟨[], [3,4], false⟩ 1 = ⟨[], [3,4], false⟩ := by decide

#print axioms right_preserved
#print axioms cancel_preserves_keys
#print axioms no_resurrection
#print axioms progress
#print axioms empty_stays_empty
#print axioms run_right_preserved

structure Vector where
  id : Nat
  scenario : String
  before : Input
  actual : Input
  width : Option Nat
  deriving FromJson, Repr

def expected (v : Vector) : Input :=
  -- Exact fixtures independently prescribe the removed unit width.
  -- General fixtures check conservation and progress for the observed width,
  -- not whether the detector chose the intended reading unit.
  back v.before (v.width.getD (v.before.leftRev.length - v.actual.leftRev.length))

def valid (v : Vector) : Bool :=
  expected v == v.actual &&
  (if rank v.before == 0 then rank v.actual == 0 else rank v.actual < rank v.before)

def compareFile (path : String) : IO UInt32 := do
  let lines ← IO.FS.lines path
  let mut total := 0
  let mut exactCount := 0
  let mut differences := 0
  let mut detected := 0
  for line in lines do
    if line.isEmpty then continue
    let parsed := Json.parse line >>= fun j => (fromJson? j : Except String Vector)
    let v ← match parsed with
      | .ok x => pure x
      | .error e => throw (IO.userError e)
    total := total + 1
    if v.width.isSome then exactCount := exactCount + 1
    if !valid v then
      differences := differences + 1
      if differences <= 20 then
        IO.println s!"DELETE_DIFF id={v.id} scenario={v.scenario} expected={repr (expected v)} actual={repr v.actual}"
    -- Positive control: mutate the suffix without changing the left stack.
    let mutant := { v with actual := { v.actual with right := 65536 :: v.actual.right } }
    if !valid mutant then detected := detected + 1
  IO.println s!"backspace bridge: total={total} exact={exactCount} differences={differences} mutationDetected={detected}"
  return if total > 0 && exactCount > 0 && differences == 0 && detected == total then 0 else 1

end BackspaceSpec

def main (args : List String) : IO UInt32 := do
  match args with
  | [path] => BackspaceSpec.compareFile path
  | _ => throw (IO.userError "usage: lean --run BackspaceSpec.lean vectors.jsonl")
