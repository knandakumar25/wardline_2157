# Online co-op on AWS (development)

A game server on your PC, registered with Amazon GameLift Servers Anywhere, and a small Lambda function that
hands out join codes. Development builds only. Nothing here is in a released game.

**Status:** the server side has not run against GameLift yet. It waits for AWS to raise this account's
Anywhere fleet limit from 0.

## One-time setup

1. Build the GameLift C# server SDK (5.5.4) and copy `GameLiftServerSDK.dll` and its `LICENSE` to
   `third_party/gamelift/`:
   `dotnet build src/GameLiftServerSDK/GameLiftServerSDK.csproj -c Release -f net10.0`
2. Sign in to an AWS CLI container named `wl-aws` (`docker exec -it wl-aws aws login --remote --region us-east-1`).
3. Deploy [template.yaml](template.yaml) as the stack `wardline-online-dev` in `us-east-1`, with
   `--capabilities CAPABILITY_IAM`.

## Playing

1. Run `tools/online_server.ps1`. It prints the join code service's address.
2. In each game window set `WARDLINE_ONLINE_URL` to that address, then start the mission scene with
   `-- --host=mission1` in the first and `-- --code=XXXXXX` (shown in the first) in the second.

The server listens on this PC only, so both games must run on it. The service's address is public and has no
sign-in: anyone who has it can start a game, so do not publish it. Delete the stack when you are not testing.
