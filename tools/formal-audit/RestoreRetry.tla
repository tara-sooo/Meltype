---- MODULE RestoreRetry ----
EXTENDS Naturals, Sequences
CONSTANT PreserveOriginal
VARIABLES current, recovery, phase, attempt
vars == <<current,recovery,phase,attempt>>
Init == /\ current = <<"old1","old2">>
        /\ recovery = <<"none","none">>
        /\ phase = 0 /\ attempt = 0
Begin == /\ phase = 0 /\ attempt < 2
         /\ attempt' = attempt + 1 /\ phase' = 1
         /\ UNCHANGED <<current,recovery>>
Copy(i) == /\ phase = 2*i-1
           /\ recovery' = IF PreserveOriginal /\ recovery[i] # "none"
                         THEN recovery ELSE [recovery EXCEPT ![i] = current[i]]
           /\ phase' = phase+1 /\ UNCHANGED <<current,attempt>>
Replace(i) == /\ phase = 2*i
              /\ current' = [current EXCEPT ![i] = IF i=1 THEN "new1" ELSE "new2"]
              /\ phase' = IF i=2 THEN 5 ELSE 3
              /\ UNCHANGED <<recovery,attempt>>
Fail == /\ phase \in 1..4 /\ phase'=0
        /\ UNCHANGED <<current,recovery,attempt>>
Next == Begin \/ Fail \/ (\E i \in 1..2 : Copy(i) \/ Replace(i))
Spec == Init /\ [][Next]_vars
Recoverable == /\ ("old1" \in {current[1],recovery[1]})
               /\ ("old2" \in {current[2],recovery[2]})
====
