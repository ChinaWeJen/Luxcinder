# Story and mission integration

## Ownership

- `Core/StoryFlowDefinition.cs` defines ordered transitions and selects a ready stage without changing game state.
- Each NPC owns its flow definition and access policies. Rania's dialogue flow is `Content/DialogueSystem/RaniaDialogue/RaniaStoryFlow.cs`.
- `MissionRegistry` owns factories, acceptance policies and rewards. An unregistered acceptance policy denies normal acceptance; debug tools can explicitly bypass it.
- `MissionWorldSystem` owns world state, objective updates, turn-in validation, item consumption, rewards and synchronization.
- `MissionPlayer` is the client mirror. Multiplayer diagnostics must distinguish local inventory from server team snapshots.
- Dialogue scripts own presentation and request mission operations. Packet handlers dispatch requests to the mission authority instead of selecting NPC-specific dialogue to authorize them.

## Adding or replacing a stage

1. Register the objective and rewards under a stable mission ID. Preserve IDs used by saves unless a migration is provided.
2. Add a `StoryStage` specifying its script, mission to complete and mission to accept. Each transition must complete the preceding stage's accepted mission.
3. Register acceptance rules for that NPC. Require actual completion of the previous mission, not merely `CanComplete`.
4. End the script with `complete <previous>` followed by `add_mission <next>`. Both compatibility commands `complete` and `accomplish` validate objectives.
5. Provide progress/idle presentation separately from transitions.

The existing Rania objectives, rewards and dialogue serve as placeholder content and can be replaced independently of the flow infrastructure.

## Updates versus queries

`IsAccomplished` must only inspect progress. Objectives that accumulate progress implement `IMissionWorldObjective.UpdateWorld`; the authority updates active objectives before checking completion. This prevents short-circuited inventory checks or debug inspection from changing the outcome.

Completion is revalidated against the actual requesting player and the mission's distributed-turn-in policy. `CanComplete` is a cached world/team indication, not permission for every player to submit.

Follow-up dialogue is marked seen after reaching its end, not while selecting or inspecting its script. Dialogue checkpoints, mission progress and shared world flags keep their existing storage formats.

## Diagnostics

Use `/luxstory` or `/luxstory Rania_Shimmer` in chat to inspect selected transitions, active script/paragraph, acceptance failures and individual objectives. In multiplayer, the command requests a fresh team snapshot; run it again after the response. Client-owned inventory observations and server snapshots are labeled separately.

`TryAccept` and `TryComplete` return `MissionOperationResult`. Rejections from normal dialogue/network entry points log the operation, mission, player, code and detail. Players receive a localized retry message. Repeated successful requests return `AlreadyApplied` without repeating acceptance effects or rewards.

Task debug tools deliberately bypass acceptance policies when forcing a mission into the accepted state. This does not bypass ordinary gameplay requests.

The existing script pair is sequential, not a database transaction: a failed completion cannot unlock its successor because acceptance checks the prerequisite again. If a dialogue closes between operations, the flow can select the completed predecessor's handoff again. Reward callback exceptions are not rolled back.

## Verification

```powershell
dotnet build Luxcinder.csproj --no-restore
dotnet test Tools/FlowTests/Luxcinder.FlowScript.Tests/Luxcinder.FlowScript.Tests.csproj
```

Tests cover stage selection, interrupted handoffs, player-specific gates, definition validation, and actual purification objective updates/save restoration using minimal host substitutes. Multiplayer synchronization and visual presentation still require a game session.
