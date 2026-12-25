# Photos of the game view with the HUD: _Output/arena/hud1.png ..
cd "$(dirname "${BASH_SOURCE[0]}")/../.."; P="$(pwd -W)"; mkdir -p _Output/arena; U="unity command --project-path $P --no-banner --timeout 60"; T="Tools/arena/Test.cs"; go(){ $U script run -- --file $T --entry $1 >/dev/null 2>&1; }
ready(){ unity status --until-ready --project-path "$P" >/dev/null 2>&1; }; pic(){ $U capture game_view --width 1920 --height 1080 --output-path "$(pwd -W)/_Output/arena/hud$1.png" 2>&1 | grep -i "warn\|error"; }
go ArenaTest.Mute; $U editor.playmode start >/dev/null 2>&1; ready; go ArenaHudLook.Calm; sleep 1.5; pic 1; go ArenaHudLook.Hurt; sleep .6; pic 2; go ArenaHudLook.Die; sleep 1; pic 3; $U editor.playmode stop >/dev/null 2>&1; ready; go ArenaTest.Unmute
