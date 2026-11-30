---- MODULE PrivateLearning ----
EXTENDS Naturals
CONSTANT DropSticky
VARIABLES fieldPrivate, live, tainted, learned, bad
vars == <<fieldPrivate, live, tainted, learned, bad>>
Init == /\ fieldPrivate = FALSE /\ live = FALSE /\ tainted = FALSE
        /\ learned = 0 /\ bad = FALSE
Change(p) == /\ fieldPrivate' = p
             /\ tainted' = IF live THEN tainted \/ p ELSE FALSE
             /\ UNCHANGED <<live, learned, bad>>
Start == /\ ~live
         /\ live' = TRUE /\ tainted' = fieldPrivate
         /\ UNCHANGED <<fieldPrivate, learned, bad>>
Cancel == /\ live /\ live' = FALSE /\ tainted' = FALSE
          /\ UNCHANGED <<fieldPrivate, learned, bad>>
Commit == /\ live /\ live' = FALSE /\ tainted' = FALSE
          /\ LET allowed == ~fieldPrivate /\ (DropSticky \/ ~tainted) IN
                /\ learned' = IF allowed THEN 1 ELSE learned
                /\ bad' = (bad \/ (allowed /\ tainted))
          /\ UNCHANGED fieldPrivate
Next == (\E p \in BOOLEAN : Change(p)) \/ Start \/ Cancel \/ Commit
Spec == Init /\ [][Next]_vars
TypeOK == /\ fieldPrivate \in BOOLEAN /\ live \in BOOLEAN /\ tainted \in BOOLEAN
          /\ learned \in 0..1 /\ bad \in BOOLEAN
NoPrivateLearning == ~bad
====
