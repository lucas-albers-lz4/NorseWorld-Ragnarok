# Prefer the SDK on PATH. Also support a private installation without a shell profile change.
if ! command -v dotnet >/dev/null; then
    export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.local/share/nwr-dotnet/11.0.101}"
    export PATH="$DOTNET_ROOT:$PATH"
fi
if ! command -v dotnet >/dev/null; then
    echo "Install the .NET 11 SDK. See dev_info/net11.md." >&2
    exit 1
fi
