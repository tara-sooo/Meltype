---- MODULE AsyncSessions ----
EXTENDS Naturals, FiniteSets
CONSTANTS Fields, MaxGen, AllowStale
VARIABLES gen, live, pending, shown
vars == <<gen, live, pending, shown>>
Init == /\ gen = [f \in Fields |-> 0]
        /\ live = [f \in Fields |-> FALSE]
        /\ pending = [f \in Fields |-> 0]
        /\ shown = [f \in Fields |-> 0]
Start(f) == /\ ~live[f] /\ gen[f] < MaxGen
            /\ gen' = [gen EXCEPT ![f] = @ + 1]
            /\ live' = [live EXCEPT ![f] = TRUE]
            /\ UNCHANGED <<pending, shown>>
Issue(f) == /\ live[f] /\ pending[f] = 0
            /\ pending' = [pending EXCEPT ![f] = gen[f]]
            /\ UNCHANGED <<gen, live, shown>>
End(f) == /\ live[f]
          /\ live' = [live EXCEPT ![f] = FALSE]
          /\ shown' = [shown EXCEPT ![f] = 0]
          /\ UNCHANGED <<gen, pending>>
Deliver(f) == /\ pending[f] # 0
              /\ shown' = IF live[f] /\ (AllowStale \/ pending[f] = gen[f])
                          THEN [shown EXCEPT ![f] = pending[f]]
                          ELSE shown
              /\ pending' = [pending EXCEPT ![f] = 0]
              /\ UNCHANGED <<gen, live>>
Next == \E f \in Fields : Start(f) \/ Issue(f) \/ End(f) \/ Deliver(f)
Spec == Init /\ [][Next]_vars
TypeOK == /\ gen \in [Fields -> 0..MaxGen]
          /\ live \in [Fields -> BOOLEAN]
          /\ pending \in [Fields -> 0..MaxGen]
          /\ shown \in [Fields -> 0..MaxGen]
NoStale == \A f \in Fields : shown[f] = 0 \/ (live[f] /\ shown[f] = gen[f])
====
