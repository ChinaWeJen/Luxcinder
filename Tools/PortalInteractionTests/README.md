# Portal activation regressions

Run `dotnet run --project Tools/PortalInteractionTests/PortalInteractionTests.csproj` from the repository root.

This lightweight host executes the actual reset item and authoritative activation action. It covers resetting an interrupted/pending arrival without a cached portal anchor, cancelling old portal projectiles while retaining unrelated projectiles, reactivation and key consumption, spawn failure rollback, and client authority guards. Rendering, tile input dispatch and multiplayer transport still require integration checks in tModLoader.
