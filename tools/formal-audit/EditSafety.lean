-- SPDX-License-Identifier: GPL-3.0-or-later
-- Copyright (C) 2026 Meltype Contributors
-- Abstract UTF-16 units, not C# semantics. The boundaryPair regions are never
-- part of the editable window; moving outside the window is not modeled.
namespace EditSafety

abbrev Units := List Nat

structure Doc where
  left : Units
  before : Units
  after : Units
  right : Units
  deriving DecidableEq, Repr

structure Edit where
  expected : Units
  replacement : Units
  fallback : Units
  canRemove : Bool
  caretBack : Nat
  deriving Repr

def authorized (d : Doc) (e : Edit) : Bool :=
  e.expected.isEmpty ||
    (e.canRemove && decide (e.expected.length ≤ d.before.length) &&
      (d.before.drop (d.before.length - e.expected.length) == e.expected))

def payload (d : Doc) (e : Edit) : Units × Units :=
  if authorized d e then
    (d.before.take (d.before.length - e.expected.length), e.replacement)
  else
    (d.before, e.fallback)

def step (d : Doc) (e : Edit) : Doc :=
  let retained := (payload d e).1
  let inserted := (payload d e).2
  let pos := inserted.length - e.caretBack
  { left := d.left, before := retained ++ inserted.take pos,
    after := inserted.drop pos ++ d.after, right := d.right }

def run (d : Doc) : List Edit → Doc
  | [] => d
  | e :: es => run (step d e) es

def boundaryPair (d : Doc) := (d.left, d.right)

def render (d : Doc) : Units := d.left ++ d.before ++ d.after ++ d.right

-- A rejected rewrite retains all previously committed editable text.
theorem rejected_retains (d : Doc) (e : Edit)
    (h : authorized d e = false) : (payload d e).1 = d.before := by
  simp [payload, h]

theorem no_permission (d : Doc) (e : Edit)
    (h : e.canRemove = false) (nonempty : e.expected.isEmpty = false) :
    authorized d e = false := by
  simp [authorized, h, nonempty]

theorem step_preserves (d : Doc) (e : Edit) :
    boundaryPair (step d e) = boundaryPair d := by
  rfl

-- Universal quantification over arbitrary edit sequences (not bounded model checking).
theorem run_preserves (d : Doc) (es : List Edit) :
    boundaryPair (run d es) = boundaryPair d := by
  induction es generalizing d with
  | nil => rfl
  | cons e es ih =>
    exact (ih (step d e)).trans (step_preserves d e)

theorem protected_in_render (d : Doc) (es : List Edit) :
    ∃ middle : Units, render (run d es) = d.left ++ middle ++ d.right := by
  have h := run_preserves d es
  have hl : (run d es).left = d.left := congrArg Prod.fst h
  have hr : (run d es).right = d.right := congrArg Prod.snd h
  exact ⟨(run d es).before ++ (run d es).after, by simp [render, hl, hr, List.append_assoc]⟩

def exampleDoc : Doc := ⟨[100], [1,2], [3], [200]⟩
example : render (step exampleDoc ⟨[2], [4,5], [5], true, 1⟩) = [100,1,4,5,3,200] := by decide
example : render (step exampleDoc ⟨[9], [4,5], [5], true, 0⟩) = [100,1,2,5,3,200] := by decide
example : render (step exampleDoc ⟨[2], [4,5], [5], false, 0⟩) = [100,1,2,5,3,200] := by decide

#print axioms rejected_retains
#print axioms no_permission
#print axioms run_preserves
#print axioms protected_in_render
end EditSafety
