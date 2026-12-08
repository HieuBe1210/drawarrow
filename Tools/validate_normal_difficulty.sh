#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
validation_dir=$(mktemp -d "${TMPDIR:-/private/tmp}/arrow-validation.XXXXXX")
export DOTNET_CLI_HOME="$validation_dir/dotnet-home"
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
python3 - "$validation_dir" <<'PY'
import pathlib,sys,re,html
out=pathlib.Path(sys.argv[1]);root=pathlib.Path.cwd()
responses=list(pathlib.Path('Library/Bee/artifacts').glob('*/Assembly-CSharp.rsp'))
if not responses: raise SystemExit('Open this project in Unity once to create compiler references.')
rsp=max(responses,key=lambda p:p.stat().st_mtime).read_text()
core=re.search(r'-r:"([^"]*UnityEngine.CoreModule.dll)"',rsp).group(1)
editor=core.split('/Unity.app/')[0] if '/Unity.app/' in core else core.split('/PlaybackEngines/')[0]
resources=pathlib.Path(editor)/'Unity.app/Contents/Resources/Scripting'
rsp=re.sub(r'^-out:.*$',f'-out:"{out}/Game.dll"',rsp,flags=re.M)
rsp=re.sub(r'^-refout:.*$',f'-refout:"{out}/Game.ref.dll"',rsp,flags=re.M)
for source in sorted(pathlib.Path('Assets/Scripts').rglob('*.cs')):
 if str(source) not in rsp:rsp+='\n"'+str(source)+'"\n'
(out/'game.rsp').write_text(rsp)
(out/'compiler-paths.txt').write_text(str(resources/'NetCoreRuntime/dotnet')+'\n'+str(resources/'DotNetSdkRoslyn/csc.dll'))
(out/'Validate.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>disable</Nullable></PropertyGroup><ItemGroup><Compile Include="{html.escape(str(root/'Tools/ValidateNormalDifficulty.cs'))}"/><Reference Include="Game"><HintPath>{out}/Game.dll</HintPath></Reference><Reference Include="UnityEngine.CoreModule"><HintPath>{html.escape(core)}</HintPath></Reference></ItemGroup></Project>''')
(out/'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>')
PY
unity_dotnet=$(sed -n '1p' "$validation_dir/compiler-paths.txt")
unity_csc=$(sed -n '2p' "$validation_dir/compiler-paths.txt")
"$unity_dotnet" "$unity_csc" "@$validation_dir/game.rsp"
dotnet build "$validation_dir/Validate.csproj" --disable-build-servers -v:q
dotnet "$validation_dir/bin/Debug/net10.0/Validate.dll" "$PWD" "${1:-Temp/NormalDifficulty/baseline-layouts.json}" "${2:-Temp/NormalDifficulty/candidate-layouts.json}" "${3:-Verification/normal-difficulty-runtime.json}"
