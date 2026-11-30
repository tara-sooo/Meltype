---- MODULE HostSessions ----
EXTENDS Naturals, FiniteSets
CONSTANTS Ids, Cap
VARIABLE sessions
Init == sessions = {}
Close == sessions' = {}
Handle(id, kind, valid, active, composing) ==
    IF ~valid THEN UNCHANGED sessions
    ELSE IF kind = "destroy" THEN sessions' = sessions \ {id}
    ELSE IF id \in sessions THEN UNCHANGED sessions
    ELSE IF kind = "create" /\ active /\ ~composing /\ Cardinality(sessions) < Cap
         THEN sessions' = sessions \cup {id}
         ELSE UNCHANGED sessions
Next == Close \/ \E id \in Ids, kind \in {"create", "other", "destroy"},
                    valid \in BOOLEAN, active \in BOOLEAN, composing \in BOOLEAN :
                    Handle(id, kind, valid, active, composing)
Spec == Init /\ [][Next]_sessions
TypeOK == sessions \subseteq Ids
Capacity == Cardinality(sessions) <= Cap
====
