using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        static Color LoadingPaper => CircuitStyle.Beige ? CircuitStyle.Background : Ink.Hex("F4F2F8");
        static Color LoadingAccent => CircuitStyle.Beige ? CircuitStyle.Accent : Ink.Hex("4F4ABD");
        static Color LoadingSlate => CircuitStyle.Beige ? CircuitStyle.ControlInk : Ink.Hex("57618C");
        const float LoadingShapeHold = .42f;
        const float LoadingFlightSpeedMultiplier = .3f;
        const float LoadingFlightDuration = .16f / LoadingFlightSpeedMultiplier;
        const float LoadingShapeGap = .18f;
        // Curated silhouettes from across the campaign, including late-game artwork.
        // Keep this explicit so startup never scans the entire level catalogue.
        static readonly int[] LoadingShapeLevels =
        {
            5, 10, 15, 36, 49, 87,
            235, 265, 670, 749, 754, 757, 873,
            1425, 1639, 1764, 1824, 2267, 2409,
            3420, 4150, 4630, 6055, 6445
        };
        const string LastLoadingShapeKey = "arrow.loading.last_shape";
        static readonly Rect LoadingShapeViewport = new Rect(0, 575, Width, 744);
        static readonly Rect LoadingShapeFit = new Rect(150, 60, Width - 300, 624);
        readonly List<Vector3> loadingArrowPoints = new List<Vector3>();
        readonly List<(ArrowMotionPath Path, Vector2 Direction, float Travel, Color Color)> loadingArrows =
            new List<(ArrowMotionPath, Vector2, float, Color)>();
        float loadingShapeStart = float.NegativeInfinity;
        int loadingShapeIndex = -1;
        Rect loadingBoardBounds;
        float loadingBoardCell;

        void DrawStartupLoading(float progress)
        {
            if (Event.current.type != EventType.Repaint) return;
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Ink.Rect(new Rect(0, 0, Screen.width, Screen.height), LoadingPaper);
            var safe = Screen.safeArea;
            float fit = Mathf.Min(safe.width / Width, safe.height / Height);
            var offset = new Vector2(safe.center.x - Width * fit * .5f,
                Screen.height - safe.center.y - Height * fit * .5f);
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(fit, fit, 1));

            DrawLoadingCircuit(false);
            DrawLoadingCircuit(true);
            Ink.TextAt(new Rect(60, 338, 960, 155), CircuitStyle.Beige ? $"Tidy <color=#{ColorUtility.ToHtmlStringRGB(LoadingAccent)}>Arrow</color>" : "Tidy <color=#4943AC>Arrow</color>",
                132, CircuitStyle.Beige ? CircuitStyle.Foreground : Ink.Hex("242944"), TextAnchor.MiddleCenter, true);
            Ink.Arrow(new Vector2(245, 528), new Vector2(714, 528), 13, LoadingAccent);

            DrawLoadingShape();
            Ink.TextAt(new Rect(120, 1340, 840, 104), "Loading…", 58,
                LoadingSlate, TextAnchor.MiddleCenter, true);
            Ink.Card(new Rect(138, 1478, 804, 74), CircuitStyle.Beige ? CircuitStyle.SoftControl : Ink.Hex("DDDCE9"), 37);
            Ink.Card(new Rect(145, 1485, 790 * Mathf.Clamp01(progress), 60), LoadingAccent, 30);
            GUI.matrix = previousMatrix;
        }

        Vector2 ProjectLoadingPoint(Vector3 point) =>
            BoardLayout.ProjectOriented(new Vector2(point.x, point.y), loadingBoardBounds,
                LoadingShapeFit.center, loadingBoardCell, false);

        void PrepareLoadingShape(int number)
        {
            var level = CircuitLevels.Load(GameMode.Classic, number - 1);
            var board = new ArrowBoard(level, fitInitialGaps: true);
            loadingBoardBounds = board.ContentBounds;
            loadingBoardCell = BoardLayout.FitScale(LoadingShapeFit, loadingBoardBounds);
            var clip = new Rect(Vector2.zero, LoadingShapeViewport.size);
            loadingArrows.Clear();
            foreach (int index in level.solution)
            {
                var exit = board.Direction(index);
                var direction = BoardLayout.ScreenDirection(new Vector2(exit.x, exit.y), false).normalized;
                var route = new ArrowMotionPath(board.Paths[index], exit, 0);
                float distance = BoardLayout.RayDistanceToEdge(ProjectLoadingPoint(board.Head(index)), direction, clip);
                float travel = (distance + 24) / loadingBoardCell + route.Length;
                var color = Color.Lerp(LoadingAccent, LoadingSlate, (index % 7) / 9f);
                loadingArrows.Add((route, direction, travel, color));
            }
        }

        void SelectNextLoadingShape()
        {
            int previous = loadingShapeIndex >= 0 ? loadingShapeIndex :
                System.Array.IndexOf(LoadingShapeLevels, PlayerPrefs.GetInt(LastLoadingShapeKey, -1));
            loadingShapeIndex = previous >= 0
                ? (previous + Random.Range(1, LoadingShapeLevels.Length)) % LoadingShapeLevels.Length
                : Random.Range(0, LoadingShapeLevels.Length);
            int number = LoadingShapeLevels[loadingShapeIndex];
            PrepareLoadingShape(number);
            PlayerPrefs.SetInt(LastLoadingShapeKey, number);
            PlayerPrefs.Save();
        }

        void DrawLoadingShape()
        {
            float now = Time.unscaledTime;
            if (float.IsNegativeInfinity(loadingShapeStart))
            {
                loadingShapeStart = now;
                SelectNextLoadingShape();
            }
            float time = now - loadingShapeStart;
            float duration = LoadingShapeHold + loadingArrows.Count * LoadingFlightDuration + LoadingShapeGap;
            if (time >= duration)
            {
                loadingShapeStart = now;
                time = 0;
                SelectNextLoadingShape();
            }

            float flightSlot = (time - LoadingShapeHold) / LoadingFlightDuration;
            int flyingIndex = Mathf.Max(-1, Mathf.FloorToInt(flightSlot));
            float width = Mathf.Clamp(loadingBoardCell * .25f, 2, 5);
            float tipLength = Mathf.Min(loadingBoardCell * .59f, width * 3.8f);
            GUI.BeginGroup(LoadingShapeViewport);
            for (int i = Mathf.Max(0, flyingIndex); i < loadingArrows.Count; i++)
            {
                var arrow = loadingArrows[i];
                float t = i == flyingIndex ? flightSlot - flyingIndex : 0;
                float travel = arrow.Travel * t * t;
                arrow.Path.Slice(travel, loadingArrowPoints, width * .3f / loadingBoardCell);
                for (int j = 1; j < loadingArrowPoints.Count; j++)
                    Ink.Line(ProjectLoadingPoint(loadingArrowPoints[j - 1]), ProjectLoadingPoint(loadingArrowPoints[j]), width, arrow.Color);
                var head = ProjectLoadingPoint(arrow.Path.Sample(arrow.Path.Length + travel));
                CircuitStyle.ArrowHead(head, arrow.Direction, tipLength, width, arrow.Color);
            }
            GUI.EndGroup();
        }

        static void DrawLoadingCircuit(bool bottom)
        {
            var wire = CircuitStyle.Beige ? Ink.Hex("DCC7AC") : Ink.Hex("DDDDEB");
            var origin = new Vector2(120, 119);
            var elbow = new Vector2(400, 119);
            var junction = new Vector2(540, 204);
            var end = new Vector2(960, 292);
            if (bottom)
            {
                origin = new Vector2(Width, Height) - origin;
                elbow = new Vector2(Width, Height) - elbow;
                junction = new Vector2(Width, Height) - junction;
                end = new Vector2(Width, Height) - end;
            }
            var bend = new Vector2(elbow.x, junction.y);
            var lastBend = new Vector2(end.x, junction.y);
            Ink.Line(origin, elbow, 8, wire);
            Ink.Line(elbow, bend, 8, wire);
            Ink.Line(bend, lastBend, 8, wire);
            Ink.Line(lastBend, end, 8, wire);
            Ink.Circle(origin, 29, wire);
            Ink.Circle(junction, 17, wire);
            Ink.Circle(end, 23, wire);
        }
    }
}
