; SPDX-License-Identifier: GPL-3.0-or-later
; KeyCounter.Add: unchecked signed Int64 sum, independently of actual .NET execution
(set-logic QF_BV)
(declare-const a (_ BitVec 64))
(declare-const b (_ BitVec 64))
(assert (bvsge a (_ bv0 64)))
(assert (bvsge b (_ bv0 64)))
(assert (= a (_ bv9223372036854775807 64)))
(assert (= b (_ bv1 64)))
(assert (bvslt (bvadd a b) (_ bv0 64)))
(check-sat)
(get-value (a b (bvadd a b)))
