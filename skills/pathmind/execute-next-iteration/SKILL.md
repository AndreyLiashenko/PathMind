---
name: pathmind-execute-next-iteration
description: >-
    Execute exactly one ready PathMind iteration from the roadmap, verify it thoroughly,
    update progress, and stop before starting the next iteration.
user-invocable: true
metadata:
  {
    "pathmind":
      {
        "category": "delivery",
        "mode": "single-iteration"
      }
  }
---

# PathMind execute-next-iteration skill

Use this skill to move the PathMind repository forward **one verified iteration at a time**.

## Trigger phrases

Invoke when the user asks for things like:
- "execute next PathMind iteration"
- "continue PathMind"
- "implement the next iteration"
- "take the next ready slice"
- "do one verified iteration"
- "advance PathMind step by step"

## Required behavior

1. Read the current roadmap and identify the **next ready iteration only**.
2. Define before coding:
   - the exact scope for this iteration
   - explicit acceptance criteria
   - verification commands
3. Implement only that iteration.
4. Verify it fully.
5. Update the running plan with:
   - what changed
   - how it was verified
   - what the next ready iteration is
6. Stop after the verified iteration is complete.

## Hard rules

- Never begin the next iteration in the same run.
- Do not broaden scope because nearby work looks convenient.
- Prefer a vertical slice that ends in runnable behavior.
- If the iteration is too large, split it into smaller execution slices and finish only the first ready slice.
- Keep context small by reading only the files needed for the current slice.
- If validation fails, fix the concrete failure before moving on.

## PathMind-specific execution order

Follow this order unless the roadmap has been intentionally changed:
1. Real graph foundation
2. Routing expansion
3. Simulation slice
4. Map UI
5. Messaging
6. Fuzzy adaptive logic
7. ML integration
8. Auth, persistence, and polish

## Default verification checklist

- `dotnet build PathMind.slnx --configuration Release`
- `dotnet test PathMind.slnx --configuration Release --no-build`
- `npm run build -- --configuration production` in `src\pathmind-web`
- plus at least one iteration-specific smoke check that proves the changed behavior

## Completion criteria

An iteration is complete only when:
- the implementation matches the defined scope
- verification passed
- the running plan was updated
- the next ready iteration is clearly identified

## Output expectations

End with a concise handoff that states:
- which iteration was completed
- what was verified
- which iteration is next
