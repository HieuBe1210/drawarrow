// Standalone .NET 10 validator using the actual compiled game ArrowBoard. Run
// Tools/validate_normal_difficulty.sh [baseline-overlay] [candidate-overlay] [report].
// Geometry stats intentionally use runtime-expanded paths and occupancy, and
// solutions are replayed through ArrowBoard.Remove including ice and key locks.
using DrawArrow;
using UnityEngine;
using System.Text.Json;
using System.Diagnostics;
var options=new JsonSerializerOptions{IncludeFields=true};
string root=args.Length>0?args[0]:"/Users/alphasoft/Documents/Project/arrow";
string oldPath=args.Length>1?args[1]:root+"/Temp/NormalDifficulty/baseline-layouts.json";
string newPath=args.Length>2?args[2]:root+"/Assets/Resources/Circuit/ClassicBlockingLayouts.json";
string reportPath=args.Length>3?args[3]:root+"/Verification/normal-difficulty-runtime.json";
var beforeOver=ReadOverlay(oldPath);var afterOver=ReadOverlay(newPath);
var candidateSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(newPath))).ToLowerInvariant();
var generationPath=Path.Combine(Path.GetDirectoryName(newPath)??".","generation.json");
var expected=File.Exists(generationPath)?JsonDocument.Parse(File.ReadAllText(generationPath)).RootElement.GetProperty("rows").EnumerateArray().ToDictionary(x=>x.GetProperty("level").GetInt32(),x=>x.Clone()):new Dictionary<int,JsonElement>();
var levels=new List<string>();
foreach(var file in Directory.GetFiles(root+"/Assets/Resources/Circuit/LevelSet0","*.json").Order())
 foreach(var level in JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("levels").EnumerateArray())levels.Add(level.GetRawText());
var diagonalField=typeof(ArrowBoard).GetField("diagonalBlockers",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
var diagonalMethod=typeof(ArrowBoard).GetMethod("DiagonalBlockerDistance",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
var rows=new List<object>();var failures=new List<string>();var timer=Stopwatch.StartNew();int changed=0,checkedCount=0;int take=Environment.GetEnvironmentVariable("ARROW_VALIDATE_LIMIT") is string limit?int.Parse(limit):int.MaxValue;
for(int i=0;i<levels.Count;i++)
{
 var before=Load(levels[i],beforeOver.GetValueOrDefault(i));var after=Load(levels[i],afterOver.GetValueOrDefault(i));
 if(i<10||before.category=="shape")
 {
  if(JsonSerializer.Serialize(before,options)!=JsonSerializer.Serialize(after,options))failures.Add($"Excluded level {i+1} changed");
  continue;
 }
 if(checkedCount>=take)break;checkedCount++;
 var oldBoard=new ArrowBoard(before,fitInitialGaps:true);var board=new ArrowBoard(after,fitInitialGaps:true);
 var beforeStats=Stats(oldBoard);var afterStats=Stats(board);
 if(afterStats.duplicateCells>beforeStats.duplicateCells)failures.Add($"New overlapping cells at {i+1}");
 foreach(var path in board.Paths)foreach(var point in path)
  if(point.x<0||point.y<0||point.x>=after.width||point.y>=after.height)failures.Add($"Out of grid at {i+1}");
 if(afterStats.edges<beforeStats.edges||afterStats.depth<beforeStats.depth||afterStats.blockedLength+.0001<beforeStats.blockedLength||afterStats.blocked<beforeStats.blocked)failures.Add($"Difficulty regression at {i+1}");
 if(afterStats.edges<=beforeStats.edges&&afterStats.depth<=beforeStats.depth&&afterStats.blockedLength<=beforeStats.blockedLength+.0001)failures.Add($"Not strictly harder at {i+1}");
 if(JsonSerializer.Serialize(before.packedFitBounds)!=JsonSerializer.Serialize(after.packedFitBounds))failures.Add($"Packed frame changed at {i+1}");
 if(oldBoard.ContentBounds!=board.ContentBounds)failures.Add($"Content bounds changed at {i+1}");
 bool MetricsMatch(JsonElement row,string field,StatsRow actual,int count)
 {
  var m=row.GetProperty(field);
  return m.GetProperty("ready").GetInt32()==count-actual.blocked&&m.GetProperty("edges").GetInt32()==actual.edges&&m.GetProperty("depth").GetInt32()==actual.depth&&Math.Abs(m.GetProperty("blockedLength").GetDouble()-actual.blockedLength)<.001;
 }
 if(expected.TryGetValue(i+1,out var expectedRow)&&(!MetricsMatch(expectedRow,"before",beforeStats,before.arrows.Length)||!MetricsMatch(expectedRow,"after",afterStats,after.arrows.Length)))failures.Add($"Generator/runtime metric mismatch at {i+1}");
 var oldReady=Enumerable.Range(0,oldBoard.Active.Length).Count(oldBoard.CanExit);var newReady=Enumerable.Range(0,board.Active.Length).Count(board.CanExit);
 if(before.width!=after.width||before.height!=after.height)failures.Add($"Grid changed at {i+1}");
 if(Math.Abs(after.arrows.Length-before.arrows.Length)>before.arrows.Length*.1+.0001)failures.Add($"Count over10% at {i+1}");
 float Length(List<Vector3> path){float sum=0;for(int j=1;j<path.Count;j++)sum+=Vector3.Distance(path[j-1],path[j]);return sum;}
 var oldLengths=oldBoard.Paths.Select(Length).ToArray();var newLengths=board.Paths.Select(Length).ToArray();
 float maxLengthChange=0;
 if(oldLengths.Length==newLengths.Length)
 {
  for(int j=0;j<oldLengths.Length;j++)
  {
   float ratio=Math.Abs(newLengths[j]-oldLengths[j])/Math.Max(.00001f,oldLengths[j]);maxLengthChange=Math.Max(maxLengthChange,ratio);
   if(ratio>.10001f)failures.Add($"Arrow length over10% at level {i+1}, arrow {j}: {oldLengths[j]} -> {newLengths[j]}");
  }
 }
 bool isChanged=JsonSerializer.Serialize(before,options)!=JsonSerializer.Serialize(after,options);if(isChanged)changed++;
 var order=after.solution??Array.Empty<int>();bool usedStored=order.Length==board.TargetCount;int solved=0;
 if(usedStored)
 {
  foreach(var arrow in order){if(!board.Remove(arrow))break;solved++;}
 }
 else
 {
  while(board.Remaining>0){int arrow=board.Hint();if(arrow<0)break;board.Remove(arrow);solved++;}
 }
 bool storedSolutionValid=board.Remaining==0;
 var actualSolution=new List<int>();
 if(board.Remaining!=0)
 {
  board=new ArrowBoard(after,fitInitialGaps:true);solved=0;
  while(board.Remaining>0){int arrow=board.Hint();if(arrow<0)break;board.Remove(arrow);actualSolution.Add(arrow);solved++;}
 }
 if(!storedSolutionValid)failures.Add($"Invalid stored solution at level {i+1}");
 if(board.Remaining!=0)failures.Add($"Unsolved level {i+1}: removed {solved}/{board.TargetCount}; stored={usedStored}");
 rows.Add(new{level=i+1,beforeCount=before.arrows.Length,afterCount=after.arrows.Length,beforeReady=oldReady,afterReady=newReady,solved,usedStored,storedSolutionValid,actualSolution,isChanged,maxLengthChange,beforeStats,afterStats});
 if(checkedCount%250==0)Console.WriteLine($"Validated {checkedCount}, failures {failures.Count}, {timer.Elapsed}");
}
File.WriteAllText(reportPath,JsonSerializer.Serialize(new{passed=failures.Count==0,candidateSha256,checkedCount,changed,elapsedSeconds=timer.Elapsed.TotalSeconds,failures,rows},new JsonSerializerOptions{WriteIndented=true,IncludeFields=true}));
Console.WriteLine($"DONE checked={checkedCount} changed={changed} failures={failures.Count} seconds={timer.Elapsed.TotalSeconds:F1} report={reportPath}");
foreach(var f in failures.Take(20))Console.WriteLine(f);
return failures.Count==0?0:1;
Dictionary<int,JsonElement> ReadOverlay(string path)=>JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("levels").EnumerateArray().ToDictionary(e=>e.GetProperty("index").GetInt32(),e=>e.Clone());
LevelData Load(string json,JsonElement entry)
{
 var level=JsonSerializer.Deserialize<LevelData>(json,options);
 if(entry.ValueKind==JsonValueKind.Undefined)return level;
 foreach(var a in entry.GetProperty("reversed").EnumerateArray())
 {
  var arrow=level.arrows[a.GetInt32()];Array.Reverse(arrow.points);UpdateDirection(arrow,level.width);
 }
 foreach(var patch in entry.GetProperty("patches").EnumerateArray())
 {
  var arrow=level.arrows[patch.GetProperty("arrow").GetInt32()];arrow.points=patch.GetProperty("points").EnumerateArray().Select(x=>x.GetInt32()).ToArray();UpdateDirection(arrow,level.width);
 }
 if(entry.TryGetProperty("removed",out var removed)){var set=removed.EnumerateArray().Select(x=>x.GetInt32()).ToHashSet();level.arrows=level.arrows.Where((_,i)=>!set.Contains(i)).ToArray();}
 level.solution=entry.GetProperty("solution").EnumerateArray().Select(x=>x.GetInt32()).ToArray();return level;
}
void UpdateDirection(ArrowData a,int width){a.dx=a.points[0]%width-a.points[1]%width;a.dy=a.points[0]/width-a.points[1]/width;}

StatsRow Stats(ArrowBoard board)
{
 int n=board.Active.Length;var deps=Enumerable.Range(0,n).Select(_=>new HashSet<int>()).ToArray();
 int duplicateCells=0;var seen=new Dictionary<Vector3Int,int>();
 for(int i=0;i<n;i++)foreach(var p in board.Paths[i])
 {
  var k=ArrowBoard.Key(p);if(seen.TryGetValue(k,out int other)&&other!=i)duplicateCells++;seen[k]=i;
 }
 if(board.Level.followDiagonalPaths)
 {
  for(int i=0;i<n;i++)diagonalMethod.Invoke(board,new object[]{i});
  var blockers=(List<(int arrow,float distance)>[])diagonalField.GetValue(board);
  for(int i=0;i<n;i++)foreach(var entry in blockers[i])deps[i].Add(entry.arrow);
 }
 else
 {
  for(int i=0;i<n;i++)
  {
   var head=board.Head(i);var dir=board.Direction(i);
   for(int step=1;step<=board.Level.width+board.Level.height+4;step++)
   {
    var p=head+dir*step;
    if(p.x<-.4f||p.y<-.4f||p.x>board.Level.width-.6f||p.y>board.Level.height-.6f)break;
    if(board.Occupancy.TryGetValue(ArrowBoard.Key(p),out int owner)&&owner!=i)deps[i].Add(owner);
   }
  }
 }
 int[] state=new int[n],depth=new int[n];
 int Visit(int i){if(state[i]==1)return n+1;if(state[i]==2)return depth[i];state[i]=1;int value=1;foreach(int j in deps[i])value=Math.Max(value,Visit(j)+1);state[i]=2;return depth[i]=value;}
 int longest=0;for(int i=0;i<n;i++)longest=Math.Max(longest,Visit(i));
 double blockedLength=0;for(int i=0;i<n;i++)if(deps[i].Count>0)for(int j=1;j<board.Paths[i].Count;j++)blockedLength+=Vector3.Distance(board.Paths[i][j-1],board.Paths[i][j]);
 return new StatsRow(deps.Count(d=>d.Count>0),deps.Sum(d=>d.Count),longest,blockedLength,duplicateCells);
}

record StatsRow(int blocked,int edges,int depth,double blockedLength,int duplicateCells);
