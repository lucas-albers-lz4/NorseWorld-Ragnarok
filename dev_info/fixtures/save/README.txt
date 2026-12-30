Golden save fixtures for NWR.Tests headless scenarios.

Format: NorseWorld save v1.21 (NWGameSpace.RGF_Version).
Files per fixture directory: rgame_8.rgp, rgame_8.rgt, rgame_8.rgj

Keep these legacy saves for compatibility tests. A current build writes
newer player records. To prepare a new baseline, use a disposable game
copy and review all three files before adding a separate fixture.
The following generators can overwrite the existing fixtures:
  dotnet NWR.Tests.dll build-fixture
  dotnet NWR.Tests.dll build-container-fixture
  dotnet NWR.Tests.dll build-effects-fixture
