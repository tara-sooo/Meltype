-- SPDX-License-Identifier: GPL-3.0-or-later
-- Copyright (C) 2026 Meltype Contributors
import Lean

namespace DeletionSemantics

set_option maxRecDepth 4096
set_option maxHeartbeats 2000000

-- Source-derived standard composition spelling table (no custom dictionary).
-- RomajiDetector.Table followed by CompositionTable, later spelling wins.
def spellings : List (String × String) := [
  ("a", "あ"),
  ("i", "い"),
  ("yi", "い"),
  ("u", "う"),
  ("whu", "う"),
  ("wu", "う"),
  ("e", "え"),
  ("o", "お"),
  ("ka", "か"),
  ("ki", "き"),
  ("ku", "く"),
  ("ke", "け"),
  ("ko", "こ"),
  ("kya", "きゃ"),
  ("kyu", "きゅ"),
  ("kyo", "きょ"),
  ("sa", "さ"),
  ("shi", "し"),
  ("si", "し"),
  ("su", "す"),
  ("se", "せ"),
  ("ce", "せ"),
  ("so", "そ"),
  ("sha", "しゃ"),
  ("sya", "しゃ"),
  ("shu", "しゅ"),
  ("syu", "しゅ"),
  ("sho", "しょ"),
  ("syo", "しょ"),
  ("she", "しぇ"),
  ("sye", "しぇ"),
  ("ta", "た"),
  ("chi", "ち"),
  ("ti", "ち"),
  ("tsu", "つ"),
  ("tu", "つ"),
  ("te", "て"),
  ("to", "と"),
  ("cha", "ちゃ"),
  ("tya", "ちゃ"),
  ("cya", "ちゃ"),
  ("chu", "ちゅ"),
  ("tyu", "ちゅ"),
  ("cyu", "ちゅ"),
  ("cho", "ちょ"),
  ("tyo", "ちょ"),
  ("cyo", "ちょ"),
  ("che", "ちぇ"),
  ("tye", "ちぇ"),
  ("cye", "ちぇ"),
  ("tha", "てゃ"),
  ("thu", "てゅ"),
  ("tho", "てょ"),
  ("na", "な"),
  ("ni", "に"),
  ("nu", "ぬ"),
  ("ne", "ね"),
  ("no", "の"),
  ("nya", "にゃ"),
  ("nyu", "にゅ"),
  ("nyo", "にょ"),
  ("nyi", "にぃ"),
  ("nye", "にぇ"),
  ("ha", "は"),
  ("hi", "ひ"),
  ("fu", "ふ"),
  ("hu", "ふ"),
  ("he", "へ"),
  ("ho", "ほ"),
  ("hya", "ひゃ"),
  ("hyu", "ひゅ"),
  ("hyo", "ひょ"),
  ("fa", "ふぁ"),
  ("hwa", "ふぁ"),
  ("fi", "ふぃ"),
  ("fyi", "ふぃ"),
  ("hwi", "ふぃ"),
  ("fe", "ふぇ"),
  ("fye", "ふぇ"),
  ("hwe", "ふぇ"),
  ("fo", "ふぉ"),
  ("hwo", "ふぉ"),
  ("fya", "ふゃ"),
  ("fyu", "ふゅ"),
  ("fyo", "ふょ"),
  ("ma", "ま"),
  ("mi", "み"),
  ("mu", "む"),
  ("me", "め"),
  ("mo", "も"),
  ("mya", "みゃ"),
  ("myu", "みゅ"),
  ("myo", "みょ"),
  ("ya", "や"),
  ("yu", "ゆ"),
  ("yo", "よ"),
  ("ra", "ら"),
  ("ri", "り"),
  ("ru", "る"),
  ("re", "れ"),
  ("ro", "ろ"),
  ("rya", "りゃ"),
  ("ryu", "りゅ"),
  ("ryo", "りょ"),
  ("wa", "わ"),
  ("wo", "を"),
  ("who", "うぉ"),
  ("wha", "うぁ"),
  ("ga", "が"),
  ("gi", "ぎ"),
  ("gu", "ぐ"),
  ("ge", "げ"),
  ("go", "ご"),
  ("gya", "ぎゃ"),
  ("gyu", "ぎゅ"),
  ("gyo", "ぎょ"),
  ("za", "ざ"),
  ("ji", "じ"),
  ("zi", "じ"),
  ("zu", "ず"),
  ("ze", "ぜ"),
  ("zo", "ぞ"),
  ("ja", "じゃ"),
  ("jya", "じゃ"),
  ("zya", "じゃ"),
  ("ju", "じゅ"),
  ("jyu", "じゅ"),
  ("zyu", "じゅ"),
  ("jo", "じょ"),
  ("jyo", "じょ"),
  ("zyo", "じょ"),
  ("je", "じぇ"),
  ("jye", "じぇ"),
  ("zye", "じぇ"),
  ("da", "だ"),
  ("di", "ぢ"),
  ("du", "づ"),
  ("de", "で"),
  ("do", "ど"),
  ("dha", "でゃ"),
  ("dhu", "でゅ"),
  ("dho", "でょ"),
  ("dya", "ぢゃ"),
  ("dyu", "ぢゅ"),
  ("dyo", "ぢょ"),
  ("ba", "ば"),
  ("bi", "び"),
  ("bu", "ぶ"),
  ("be", "べ"),
  ("bo", "ぼ"),
  ("bya", "びゃ"),
  ("byu", "びゅ"),
  ("byo", "びょ"),
  ("pa", "ぱ"),
  ("pi", "ぴ"),
  ("pu", "ぷ"),
  ("pe", "ぺ"),
  ("po", "ぽ"),
  ("pya", "ぴゃ"),
  ("pyu", "ぴゅ"),
  ("pyo", "ぴょ"),
  ("twa", "とぁ"),
  ("twi", "とぃ"),
  ("twe", "とぇ"),
  ("twu", "とぅ"),
  ("two", "とぉ"),
  ("dwa", "どぁ"),
  ("dwi", "どぃ"),
  ("dwe", "どぇ"),
  ("dwu", "どぅ"),
  ("dwo", "どぉ"),
  ("kyi", "きぃ"),
  ("kye", "きぇ"),
  ("gyi", "ぎぃ"),
  ("gye", "ぎぇ"),
  ("syi", "しぃ"),
  ("zyi", "じぃ"),
  ("jyi", "じぃ"),
  ("dyi", "ぢぃ"),
  ("dye", "ぢぇ"),
  ("hyi", "ひぃ"),
  ("hye", "ひぇ"),
  ("byi", "びぃ"),
  ("bye", "びぇ"),
  ("pyi", "ぴぃ"),
  ("pye", "ぴぇ"),
  ("myi", "みぃ"),
  ("mye", "みぇ"),
  ("ryi", "りぃ"),
  ("rye", "りぇ"),
  ("kwi", "くぃ"),
  ("kwu", "くぅ"),
  ("kwe", "くぇ"),
  ("kwo", "くぉ"),
  ("gwi", "ぐぃ"),
  ("gwu", "ぐぅ"),
  ("gwe", "ぐぇ"),
  ("gwo", "ぐぉ"),
  ("swa", "すぁ"),
  ("swi", "すぃ"),
  ("swu", "すぅ"),
  ("swe", "すぇ"),
  ("swo", "すぉ"),
  ("zwa", "ずぁ"),
  ("zwi", "ずぃ"),
  ("zwu", "ずぅ"),
  ("zwe", "ずぇ"),
  ("zwo", "ずぉ"),
  ("xa", "ぁ"),
  ("la", "ぁ"),
  ("xi", "ぃ"),
  ("li", "ぃ"),
  ("xyi", "ぃ"),
  ("lyi", "ぃ"),
  ("xu", "ぅ"),
  ("lu", "ぅ"),
  ("xe", "ぇ"),
  ("le", "ぇ"),
  ("xye", "ぇ"),
  ("lye", "ぇ"),
  ("xo", "ぉ"),
  ("lo", "ぉ"),
  ("xya", "ゃ"),
  ("lya", "ゃ"),
  ("xyu", "ゅ"),
  ("lyu", "ゅ"),
  ("xyo", "ょ"),
  ("lyo", "ょ"),
  ("xtu", "っ"),
  ("ltu", "っ"),
  ("xtsu", "っ"),
  ("ltsu", "っ"),
  ("xwa", "ゎ"),
  ("lwa", "ゎ"),
  ("xka", "ゕ"),
  ("lka", "ゕ"),
  ("xke", "ゖ"),
  ("lke", "ゖ"),
  ("xn", "ん"),
  ("va", "ゔぁ"),
  ("vi", "ゔぃ"),
  ("vu", "ゔ"),
  ("ve", "ゔぇ"),
  ("vo", "ゔぉ"),
  ("ye", "いぇ"),
  ("wi", "うぃ"),
  ("whi", "うぃ"),
  ("we", "うぇ"),
  ("whe", "うぇ"),
  ("wyi", "ゐ"),
  ("wye", "ゑ"),
  ("thi", "てぃ"),
  ("dhi", "でぃ"),
  ("the", "てぇ"),
  ("dhe", "でぇ"),
  ("qi", "くぃ"),
  ("qe", "くぇ"),
  ("qo", "くぉ"),
  ("ca", "か"),
  ("ci", "し"),
  ("cu", "く"),
  ("co", "こ"),
  ("cyi", "ちぃ"),
  ("tyi", "ちぃ"),
  ("kwa", "くぁ"),
  ("gwa", "ぐぁ"),
  ("tsa", "つぁ"),
  ("tsi", "つぃ"),
  ("tse", "つぇ"),
  ("tso", "つぉ")
]

structure Unit where
  raw : List Char
  kana : String
  deriving DecidableEq, BEq, Repr

structure Reading where
  units : List Unit
  pending : List Char
  deriving DecidableEq, BEq, Repr

def raw (r : Reading) : List Char := r.units.flatMap Unit.raw ++ r.pending

def consonant (c : Char) : Bool :=
  decide ('a' ≤ c ∧ c ≤ 'z') && !(['a','i','u','e','o'].contains c)

def hasPrefix (a b : List Char) : Bool := b.take a.length == a

def longest (keys : List Char) : Option (String × String) :=
  spellings.foldl (fun best p =>
    if hasPrefix p.1.toList keys && decide (p.1.length > (best.map (fun x => x.1.length)).getD 0)
    then some p else best) none

def waiting (keys : List Char) : Bool :=
  keys == ['n'] || keys == ['t','c'] ||
  spellings.any (fun p => hasPrefix keys p.1.toList)

def nWidth : List Char → Nat
  | 'n' :: 'n' :: _ => 2
  | 'n' :: c :: _ => if consonant c && c != 'y' then 1 else 0
  | _ => 0

def geminate : List Char → Bool
  | c :: d :: rest =>
    consonant c && c != 'n' && (c == d || (c == 't' && d == 'c' && rest.head? == some 'h'))
  | _ => false

-- Executable refinement of AnalyzeFragment/Normalize for lowercase standard
-- romaji. Each recursion consumes at least one raw key or returns pending.
-- Fuel is the raw key count, not an externally supplied deletion width.
def parseFuel : Nat → List Char → Reading
  | 0, keys => ⟨[], keys⟩
  | _fuel+1, [] => ⟨[], []⟩
  | fuel+1, c :: cs =>
    let keys := c :: cs
    let n := nWidth keys
    let emit (w : Nat) (kana : String) : Reading :=
      let r := parseFuel fuel (keys.drop w)
      ⟨⟨keys.take w, kana⟩ :: r.units, r.pending⟩
    if n > 0 then emit n "ん"
    else if geminate keys then emit 1 "っ"
    else match longest keys with
      | some (spelling, kana) => emit spelling.length kana
      | none => if waiting keys then ⟨[], keys⟩ else emit 1 (String.singleton c)

def parse (keys : List Char) : Reading := parseFuel keys.length keys

-- A preserved prefix corresponds to TypedKey.Kept/KeptRaw. The remainder
-- is read afresh. This models the relevant reachable subset of KeepUnits:
-- a completed one-key kana can be retained even if its lookahead is removed.
structure State where
  kept : List Unit
  fresh : List Char
  deriving DecidableEq, BEq, Repr

def read (s : State) : Reading :=
  let r := parse s.fresh
  ⟨s.kept ++ r.units, r.pending⟩

def typed (s : State) : List Char := s.kept.flatMap Unit.raw ++ s.fresh

def append (s : State) (keys : List Char) : State := {s with fresh := s.fresh ++ keys}

-- The selected lattice segment is represented by its start in raw keys and
-- language. All starts are permitted in the abstract analysis; no dictionary
-- score is assumed. A boundary at a unit edge keeps its reading; a boundary
-- inside a unit re-parses the fragment (UnitsInRawRange).
inductive Mode where
  | kana | english | autoJapanese (start : Nat) | autoEnglish
  deriving DecidableEq, Repr

def alignedTail : List Unit → Nat → Option (List Unit)
  | us, 0 => some us
  | [], _ => none
  | u :: us, n+1 =>
    if n+1 < u.raw.length then none
    else alignedTail us (n+1-u.raw.length)

def tailReading (s : State) (start : Nat) : Reading :=
  let r := read s
  match alignedTail r.units start with
  | some us => ⟨us, r.pending⟩
  | none => parse ((typed s).drop start)

def lastWidth (r : Reading) : Nat :=
  if !r.pending.isEmpty then 1 else
    (r.units.getLast?).map (fun u => u.raw.length) |>.getD 0

-- Independent specification: delete the last displayed *reading unit*,
-- using the authoritative preserved reading where boundaries align.
-- Kanji surfaces may change on re-conversion; their glyph count is not
-- a measure of the raw keys that should be removed.
def specWidth (s : State) : Mode → Nat
  | .kana => lastWidth (read s)
  | .english | .autoEnglish => if (typed s).isEmpty then 0 else 1
  | .autoJapanese start => lastWidth (tailReading s start)

-- Source-shaped rule of RemovedKeys and TailLength. The automatic Japanese
-- branch re-parses the segment unconditionally, even at an aligned boundary.
def coreWidth (s : State) (m : Mode) : Nat :=
  let r := read s
  if !r.pending.isEmpty then 1
  else if r.units.isEmpty then 0
  else match m with
    | .kana => lastWidth r
    | .english | .autoEnglish => 1
    | .autoJapanese start =>
      let f := parse ((typed s).drop start)
      if f.pending.isEmpty && !f.units.isEmpty then lastWidth f else lastWidth r

def erase (keys : List Char) (width : Nat) : List Char :=
  (keys.reverse.drop width).reverse

def specDelete (s : State) (m : Mode) := erase (typed s) (specWidth s m)
def coreDelete (s : State) (m : Mode) := erase (typed s) (coreWidth s m)

-- The choice of width is part of the semantics, not a test oracle.
-- A mismatched in-range width necessarily changes the retained raw input.
theorem width_mismatch_changes_retained_keys (keys : List Char) (a b : Nat)
    (ha : a ≤ keys.length) (hb : b ≤ keys.length) (h : a ≠ b) :
    erase keys a ≠ erase keys b := by
  intro eq
  have len := congrArg List.length eq
  simp [erase, List.length_drop] at len
  omega

theorem erase_length (keys : List Char) (w : Nat) :
    (erase keys w).length = keys.length - w := by
  simp [erase, List.length_drop]

theorem strict_progress (keys : List Char) (w : Nat)
    (hk : 0 < keys.length) (hw : 0 < w) :
    (erase keys w).length < keys.length := by
  rw [erase_length]
  omega

-- The next state is computed from the deletion result, not prescribed by
-- the witness. Keep every complete unit before the deletion boundary,
-- then preserve a one-key nonliteral kana if re-reading would change it.
-- The kept-prefix representation abstracts earlier stable units; it is
-- not an exact implementation of arbitrary Settlement/KeepUnits histories.
def completePrefix : List Unit → Nat → List Unit
  | [], _ => []
  | u :: us, n =>
    if u.raw.length ≤ n then u :: completePrefix us (n - u.raw.length)
    else []

def unitsRaw (us : List Unit) : List Char := us.flatMap Unit.raw

def keepBoundary (us reread : List Unit) : Nat :=
  ((us.zipIdx).foldl (fun cut (u,i) =>
    if u.raw.length == 1 && u.kana.toList != u.raw &&
       reread[i]? != some u then i+1 else cut) 0)

def advance (s : State) (width : Nat) : State :=
  let remaining := erase (typed s) width
  let old := read s
  let existing := completePrefix s.kept remaining.length
  let base : State := ⟨existing, remaining.drop (unitsRaw existing).length⟩
  if !old.pending.isEmpty then base
  else
    let whole := completePrefix old.units remaining.length
    let keep := max existing.length (keepBoundary whole (read base).units)
    let kept := whole.take keep
    ⟨kept, remaining.drop (unitsRaw kept).length⟩

def coreBack (s : State) (m : Mode) : State := advance s (coreWidth s m)
def specBack (s : State) (m : Mode) : State := advance s (specWidth s m)

def seed : State := ⟨[], "nka".toList⟩
def retained : State := coreBack seed .kana
def witness : State := append retained "na".toList

-- Derive a reachable-shaped sequence through a parser, not a supplied width:
-- type nka (んか), delete ka retaining the n reading, append na (んな).
-- Actual auto-Japanese lattice reachability is checked separately in Core.
example : (read seed).units = [⟨"n".toList, "ん"⟩, ⟨"ka".toList, "か"⟩] := by decide
example : specDelete seed .kana = typed retained := by decide
example : retained = ⟨[⟨"n".toList, "ん"⟩], []⟩ := by decide
example : (read witness).units = [⟨"n".toList, "ん"⟩, ⟨"na".toList, "な"⟩] := by decide
example : (parse (typed witness)).units = [⟨"nn".toList, "ん"⟩, ⟨"a".toList, "あ"⟩] := by decide

theorem witness_widths :
    specWidth witness (.autoJapanese 0) = 2 ∧ coreWidth witness (.autoJapanese 0) = 1 := by decide

theorem witness_retained_difference :
    specDelete witness (.autoJapanese 0) = "n".toList ∧
    coreDelete witness (.autoJapanese 0) = "nn".toList := by decide

theorem witness_after_reading :
    (read (specBack witness (.autoJapanese 0))).pending = [] ∧
    (read (coreBack witness (.autoJapanese 0))).pending = ['n'] := by decide

theorem no_unconditional_refinement :
    ¬ (∀ s : State, ∀ m : Mode, specDelete s m = coreDelete s m) := by
  intro h
  have bad := h witness (.autoJapanese 0)
  have hs := witness_retained_difference
  rw [hs.1, hs.2] at bad
  exact (by decide : "n".toList ≠ "nn".toList) bad

-- An exhaustive finite family of preserved-n plus n-vowel suffixes is
-- reduced by the kernel. Each is a concrete member of the model, not a
-- claim that the weighted lattice always selects Japanese in production.
def witnessFamily : List State :=
  ["na", "ni", "nu", "ne", "no"].map (fun x => append retained x.toList)

theorem family_mismatch :
    witnessFamily.all (fun s => specWidth s (.autoJapanese 0) != coreWidth s (.autoJapanese 0)) = true := by decide

#print axioms width_mismatch_changes_retained_keys
#print axioms erase_length
#print axioms strict_progress
#print axioms witness_widths
#print axioms witness_retained_difference
#print axioms witness_after_reading
#print axioms no_unconditional_refinement
#print axioms family_mismatch


-- Stage 11: independent suffix proof and boundary-aware repair.
-- The original counterexample and the original implementation model remain
-- unchanged. The repair uses the last unit of the whole stored reading;
-- the specification uses the suffix selected by the Japanese segment.

theorem alignedTail_suffix (units : List Unit) (start : Nat) (tail : List Unit)
    (h : alignedTail units start = some tail) :
    ∃ pre, units = pre ++ tail := by
  induction units generalizing start with
  | nil =>
    cases start with
    | zero =>
      have ht : ([] : List Unit) = tail := Option.some.inj h
      exact ⟨[], ht⟩
    | succ n => simp [alignedTail] at h
  | cons x xs ih =>
    cases start with
    | zero =>
      exact ⟨[], Option.some.inj h⟩
    | succ n =>
      simp only [alignedTail] at h
      split at h
      · contradiction
      · obtain ⟨pre, he⟩ := ih _ h
        exact ⟨x :: pre, by simp [he]⟩

theorem getLast_append_unit (pre : List Unit) (u : Unit) (tail : List Unit) :
    (pre ++ u :: tail).getLast? = (u :: tail).getLast? := by
  induction pre with
  | nil => rfl
  | cons x xs ih =>
    cases xs with
    | nil => rfl
    | cons y ys => exact ih

theorem alignedTail_last (units : List Unit) (start : Nat) (u : Unit) (tail : List Unit)
    (h : alignedTail units start = some (u :: tail)) :
    units.getLast? = (u :: tail).getLast? := by
  obtain ⟨pre, he⟩ := alignedTail_suffix units start (u :: tail) h
  rw [he]
  exact getLast_append_unit pre u tail

def repairedWidth (s : State) (m : Mode) : Nat :=
  if !(read s).pending.isEmpty then coreWidth s m
  else match m with
    | .autoJapanese start =>
      match alignedTail (read s).units start with
      | some (_ :: _) => lastWidth (read s)
      | _ => coreWidth s m
    | _ => coreWidth s m

def repairedDelete (s : State) (m : Mode) := erase (typed s) (repairedWidth s m)
def repairedBack (s : State) (m : Mode) := advance s (repairedWidth s m)

-- Universal over every modeled state, every nonempty aligned Japanese
-- suffix, and arbitrary token lengths (not an enumerated set of inputs).
theorem repaired_aligned (s : State) (start : Nat) (u : Unit) (tail : List Unit)
    (h : alignedTail (read s).units start = some (u :: tail))
    (hp : (read s).pending = []) :
    repairedWidth s (.autoJapanese start) = specWidth s (.autoJapanese start) := by
  have e := alignedTail_last (read s).units start u tail h
  simp [repairedWidth, specWidth, tailReading, h, hp, lastWidth, e]

theorem repaired_aligned_transition (s : State) (start : Nat) (u : Unit) (tail : List Unit)
    (h : alignedTail (read s).units start = some (u :: tail))
    (hp : (read s).pending = []) :
    repairedBack s (.autoJapanese start) = specBack s (.autoJapanese start) := by
  unfold repairedBack specBack
  rw [repaired_aligned s start u tail h hp]

-- Inside-unit splits are important for mixed English/Japanese input.
-- The repair intentionally leaves this branch and its pending fallback
-- unchanged. Equality with the independent fragment specification is
-- proved when the fragment has a complete, nonempty reading.
theorem repaired_split_unchanged (s : State) (start : Nat)
    (h : alignedTail (read s).units start = none) :
    repairedWidth s (.autoJapanese start) = coreWidth s (.autoJapanese start) := by
  simp [repairedWidth, h]

theorem repaired_split_complete (s : State) (start : Nat)
    (h : alignedTail (read s).units start = none)
    (hp : (read s).pending.isEmpty = true)
    (hu : (read s).units.isEmpty = false)
    (hfp : (parse ((typed s).drop start)).pending.isEmpty = true)
    (hfu : (parse ((typed s).drop start)).units.isEmpty = false) :
    repairedWidth s (.autoJapanese start) = specWidth s (.autoJapanese start) := by
  rw [repaired_split_unchanged s start h]
  simp [coreWidth, specWidth, tailReading, h, hp, hu, hfp, hfu]

theorem repaired_pending_unchanged (s : State) (m : Mode)
    (h : (read s).pending.isEmpty = false) :
    repairedWidth s m = coreWidth s m := by
  simp [repairedWidth, h]

theorem repaired_other_modes (s : State) :
    repairedWidth s .kana = coreWidth s .kana ∧
    repairedWidth s .english = coreWidth s .english ∧
    repairedWidth s .autoEnglish = coreWidth s .autoEnglish := by
  simp [repairedWidth]

-- A cursor split: deletion on the left cannot change the right raw keys.
-- This is a compositional specification of the split, not a proof of C#
-- WithBeforeCaret or of live converter state.
def cursorBack (s : State) (right : List Char) (m : Mode) : State × List Char :=
  (repairedBack s m, right)

theorem cursor_right_preserved (s : State) (right : List Char) (m : Mode) :
    (cursorBack s right m).2 = right := rfl

-- Under-deletion is not the only failure: retained n followed by a vowel
-- or a y-mora can be over-deleted. A retained geminate has a similar risk.
def nVowel : State := append retained "a".toList
def nYouon : State := append retained "ya".toList
def geminateKept : State := coreBack ⟨[], "kka".toList⟩ .kana
def geminateVowel : State := append geminateKept "a".toList

theorem repair_known_witness :
    repairedWidth witness (.autoJapanese 0) = 2 ∧
    repairedDelete witness (.autoJapanese 0) = "n".toList := by decide

theorem n_vowel_overdelete :
    specWidth nVowel (.autoJapanese 0) = 1 ∧
    coreWidth nVowel (.autoJapanese 0) = 2 ∧
    repairedDelete nVowel (.autoJapanese 0) = "n".toList ∧
    coreDelete nVowel (.autoJapanese 0) = [] := by decide

theorem n_y_overdelete :
    specWidth nYouon (.autoJapanese 0) = 2 ∧
    coreWidth nYouon (.autoJapanese 0) = 3 ∧
    repairedDelete nYouon (.autoJapanese 0) = "n".toList ∧
    coreDelete nYouon (.autoJapanese 0) = [] := by decide

theorem geminate_overdelete :
    specWidth geminateVowel (.autoJapanese 0) = 1 ∧
    coreWidth geminateVowel (.autoJapanese 0) = 2 ∧
    repairedDelete geminateVowel (.autoJapanese 0) = "k".toList ∧
    coreDelete geminateVowel (.autoJapanese 0) = [] := by decide

-- A naive "always use the last stored unit" fix regresses known mixed
-- boundaries. These are conditional on the named lattice split.
theorem mixed_medals :
    lastWidth (read ⟨[], "medalsha".toList⟩) = 3 ∧
    repairedWidth ⟨[], "medalsha".toList⟩ (.autoJapanese 6) = 2 := by decide
theorem mixed_python :
    lastWidth (read ⟨[], "pythonno".toList⟩) = 1 ∧
    repairedWidth ⟨[], "pythonno".toList⟩ (.autoJapanese 6) = 2 := by decide

-- Derive a finite family of candidates from actual parser rules and
-- deletion transitions, rather than assuming the deleted widths.
-- Core independently checks the precise antecedent, including the actual
-- selected segment. Nonmatching antecedents are not product bugs.
def charsString (xs : List Char) : String :=
  String.intercalate "" (xs.map String.singleton)

def unitSignature (r : Reading) : String :=
  String.intercalate "|" (r.units.map (fun u => charsString u.raw ++ ":" ++ u.kana))

def scanSeeds : List String := ["nka","kka","ssa","matcha","kitte","ffu","ppa","ttya"]
def candidateRows : List String :=
  scanSeeds.flatMap fun seedText =>
    let kept := coreBack ⟨[], seedText.toList⟩ .kana
    spellings.filterMap fun p =>
      let s := append kept p.1.toList
      let r := read s
      let old := coreWidth s (.autoJapanese 0)
      let expect := specWidth s (.autoJapanese 0)
      if r.pending.isEmpty && old != expect && !kept.kept.isEmpty then
        some (String.intercalate "\t" [seedText,p.1,unitSignature r,
          charsString (typed s),toString old,toString expect,
          charsString (coreDelete s (.autoJapanese 0)),
          charsString (repairedDelete s (.autoJapanese 0))])
      else none

#print axioms alignedTail_suffix
#print axioms alignedTail_last
#print axioms repaired_aligned
#print axioms repaired_aligned_transition
#print axioms repaired_split_unchanged
#print axioms repaired_split_complete
#print axioms repaired_pending_unchanged
#print axioms repaired_other_modes
#print axioms cursor_right_preserved
#print axioms repair_known_witness
#print axioms n_vowel_overdelete
#print axioms n_y_overdelete
#print axioms geminate_overdelete
#print axioms mixed_medals
#print axioms mixed_python

end DeletionSemantics

def main (args : List String) : IO UInt32 := do
  match args with
  | [path] =>
    let rows := DeletionSemantics.candidateRows
    IO.FS.writeFile path (String.intercalate "\n" rows ++ "\n")
    IO.println s!"formal scan: states={DeletionSemantics.scanSeeds.length * DeletionSemantics.spellings.length} candidates={rows.length}"
    return if rows.isEmpty then 1 else 0
  | _ => throw (IO.userError "usage: lean --run DeletionSemantics.lean candidates.tsv")
