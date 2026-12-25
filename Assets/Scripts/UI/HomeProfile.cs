using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        int avatarColumns = 4, visibleAvatarRows;
        const float AvatarRowHeight = 200;
        const string ProfileNameControl = "ProfileName";
        static readonly string[] AvatarColors = new string[ProgressData.ProfileAvatarCount]
        {
            "7560C7", "2C857B", "C36D47", "427AB0",
            "AC5586", "80714D", "586AB3", "477B5B",
            "AA681D", "437DA5", "9E5273", "5C58A0",
            "437D58", "B45645", "356F85", "575377"
        };
        bool profileOpen, renameOpen, focusProfileName;
        float renameStartedAt;
        string draftProfileName, profileError, renameInput, renameError;
        int draftAvatar;
        GUIStyle profileNameStyle;
        TouchScreenKeyboard profileKeyboard;
        Vector2 avatarPress;
        float avatarScroll, avatarScrollTarget, avatarScrollStart, avatarScrollVelocity;
        bool avatarScrollTracking, avatarDragging;
        int avatarScrollFrame = -1;
        int AvatarRowCount => (AvatarColors.Length + avatarColumns - 1) / avatarColumns;

        static void DrawFramedAvatar(Rect rect, int index)
        {
            float rim = rect.width * .065f;
            float radius = rect.width * .21f;
            Rect Expand(float amount) => Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount,
                rect.xMax + amount, rect.yMax + amount);
            var shadow = Expand(rim);
            shadow.y += rim * .55f;
            Ink.Card(shadow, Ink.WithAlpha(Color.black, .18f), radius + rim);
            Ink.Card(Expand(rim), CircuitStyle.Beige ? Ink.Hex("996436") : CircuitStyle.Accent, radius + rim);
            float inner = rim * .57f;
            Ink.Card(Expand(inner), CircuitStyle.Beige ? Ink.Hex("FFE3AC") : CircuitStyle.Panel, radius + inner);
            DrawProfileAvatar(rect, index);
        }

        static void DrawInsetNameFrame(Rect rect)
        {
            bool night = CircuitStyle.Theme == 2;
            var fill = CircuitStyle.Beige ? Ink.Hex("EBDABF") :
                Color.Lerp(CircuitStyle.Background, Color.black, night ? .24f : .07f);
            float radius = rect.height * .28f;
            // Light lower lip and shadow inside the top edge.
            Ink.Card(rect, Color.Lerp(CircuitStyle.Panel, Color.white, night ? .16f : .72f), radius);
            Ink.Card(new Rect(rect.x, rect.y, rect.width, rect.height - 4),
                Color.Lerp(fill, Color.black, night ? .6f : .23f), radius);
            Ink.Card(new Rect(rect.x + 2, rect.y + 4, rect.width - 4, rect.height - 9),
                Color.Lerp(fill, Color.black, .09f), radius - 2);
            Ink.Card(new Rect(rect.x + 4, rect.y + 8, rect.width - 8, rect.height - 14), fill, radius - 4);
        }

        bool DrawHomeAvatar(Rect rect)
        {
            var matrix = Ink.BeginButtonVisual(rect);
            DrawFramedAvatar(rect, Progress.avatarIndex);
            GUI.matrix = matrix;
            return Ink.HitButton(rect, new GUIContent(string.Empty, "Profile"), GUIStyle.none);
        }

        void OpenHomeProfile()
        {
            draftProfileName = string.IsNullOrWhiteSpace(Progress.playerName) ? "Player" : Progress.playerName;
            draftAvatar = Mathf.Clamp(Progress.avatarIndex, 0, AvatarColors.Length - 1);
            visibleAvatarRows = 0;
            avatarScrollVelocity = 0;
            avatarScrollTracking = avatarDragging = false;
            profileError = "";
            profileOpen = true;
        }

        void CloseHomeProfile()
        {
            CloseProfileRename();
            profileOpen = false;
        }

        void DrawHomeProfile()
        {
            var homeMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Ink.Rect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .58f * overlayShadeOpacity));
            GUI.matrix = homeMatrix;
            var panel = overlayPanel;
            GUI.enabled = !renameOpen;
            CircuitStyle.RaisedCard(panel, CircuitStyle.Panel, 42);
            int previousColumns = avatarColumns;
            avatarColumns = Mathf.Clamp(Mathf.FloorToInt((panel.width - 108) / 200), 4, 8);
            int rows = Mathf.Clamp(Mathf.FloorToInt((panel.height - 540) / AvatarRowHeight), 2, AvatarRowCount);
            if (rows != visibleAvatarRows || previousColumns != avatarColumns)
            {
                visibleAvatarRows = rows;
                int firstRow = Mathf.Clamp(draftAvatar / avatarColumns - rows + 1, 0, AvatarRowCount - rows);
                avatarScroll = avatarScrollTarget = firstRow * AvatarRowHeight;
                avatarScrollVelocity = 0;
                avatarScrollTracking = avatarDragging = false;
            }
            float extra = panel.height - 540 - rows * AvatarRowHeight;
            float left = panel.x + 42;
            float contentWidth = panel.width - 84;
            float infoTop = panel.y + 116 + extra * .25f;
            Ink.TextAt(new Rect(left, panel.y + 12 + extra * .1f, contentWidth, 92),
                "Profile", 74, FG, TextAnchor.MiddleCenter, true);

            DrawFramedAvatar(new Rect(left, infoTop, 166, 166), draftAvatar);
            Ink.TextAt(new Rect(left + 192, infoTop, contentWidth - 192, 52), "Name", 36, FG);
            var nameRect = new Rect(left + 192, infoTop + 58, contentWidth - 192, 108);
            DrawInsetNameFrame(nameRect);
            var input = new Rect(nameRect.x + 20, nameRect.y, nameRect.width - 204, nameRect.height);
            Ink.TextAt(input, ProfileNames.Normalize(draftProfileName), 44, FG, TextAnchor.MiddleLeft);
            bool tapName = Ink.HitButton(input, new GUIContent(string.Empty, "Change name"), GUIStyle.none);
            bool tapEdit = Ink.Button(new Rect(nameRect.xMax - 170, nameRect.y + 12, 156, 84), "Edit",
                CircuitStyle.Accent, Color.white, 33);
            if (tapName || tapEdit)
            {
                OpenProfileRename();
                GUI.enabled = false;
            }

            float gridTop = panel.y + 356 + extra * .58f;
            Ink.TextAt(new Rect(left, gridTop - 62, contentWidth, 56), "Avatar", 40, FG, TextAnchor.MiddleLeft, true);
            DrawProfileAvatarPicker(new Rect(left, gridTop, contentWidth, rows * AvatarRowHeight));

            float buttonTop = panel.yMax - 136 - extra * .15f;
            if (!string.IsNullOrEmpty(profileError))
                Ink.TextAt(new Rect(left, buttonTop - 46, contentWidth, 44), profileError, 28, Ink.Red, TextAnchor.MiddleCenter);
            bool cancel = Ink.Button(new Rect(left, buttonTop, 276, 108), "Cancel", CircuitStyle.Background, FG, 40);
            bool save = Ink.Button(new Rect(left + 300, buttonTop, contentWidth - 300, 108), "Save", CircuitStyle.Accent, Color.white, 47);
            GUI.enabled = true;
            if (renameOpen)
            {
                var profileMatrix = GUI.matrix;
                float renameFit = Mathf.Min(gameViewport.width / (780 + 2 * PopupMargin),
                    gameViewport.height / (440 + 2 * PopupMargin));
                GUI.matrix = profileMatrix * Matrix4x4.TRS(gameViewport.center,
                    Quaternion.identity, new Vector3(renameFit, renameFit, 1)) *
                    Matrix4x4.Translate(new Vector3(-540, -555, 0));
                DrawOverlayEntry(DrawProfileRename,
                    Mathf.Clamp01((Time.unscaledTime - renameStartedAt) / ScreenTransitionDuration),
                    pivot: new Vector2(540, 555));
                GUI.matrix = profileMatrix;
                return;
            }
            if (cancel)
            {
                CloseHomeProfile();
                return;
            }
            if (!save) return;

            string name = ProfileNames.Normalize(draftProfileName);
            if (name.Length == 0)
            {
                profileError = "Enter a name to save your profile.";
                return;
            }
            Progress.playerName = name;
            Progress.avatarIndex = draftAvatar;
            SaveStore.Save(Progress);
            CloseHomeProfile();
        }

        void DrawProfileAvatarPicker(Rect viewport)
        {
            float maxScroll = (AvatarRowCount - visibleAvatarRows) * AvatarRowHeight;
            var pointer = Event.current;
            if (GUI.enabled && pointer.type == EventType.MouseDown && pointer.button == 0 &&
                viewport.Contains(pointer.mousePosition))
            {
                avatarScrollTracking = true;
                avatarDragging = false;
                avatarPress = pointer.mousePosition;
                avatarScrollStart = avatarScroll;
            }
            else if (avatarScrollTracking && pointer.type == EventType.MouseDrag)
            {
                var delta = pointer.mousePosition - avatarPress;
                if (avatarDragging || (Mathf.Abs(delta.y) > 14 && Mathf.Abs(delta.y) > Mathf.Abs(delta.x)))
                {
                    if (!avatarDragging) Ink.CancelButtonAnimation();
                    avatarDragging = true;
                    avatarScroll = Mathf.Clamp(avatarScrollStart - delta.y, 0, maxScroll);
                    pointer.Use();
                }
            }
            else if (avatarScrollTracking && (pointer.type == EventType.MouseUp || pointer.type == EventType.Ignore))
            {
                avatarScrollTracking = false;
                if (avatarDragging)
                {
                    avatarDragging = false;
                    avatarScrollVelocity = 0;
                    avatarScrollTarget = Mathf.Clamp(Mathf.Round(avatarScroll / AvatarRowHeight) * AvatarRowHeight, 0, maxScroll);
                    if (pointer.type == EventType.MouseUp) pointer.Use();
                }
            }
            else if (GUI.enabled && pointer.type == EventType.ScrollWheel && viewport.Contains(pointer.mousePosition))
            {
                avatarScrollTarget = Mathf.Clamp(avatarScrollTarget + Mathf.Sign(pointer.delta.y) * AvatarRowHeight, 0, maxScroll);
                pointer.Use();
            }
            if (!avatarDragging && pointer.type == EventType.Repaint && avatarScrollFrame != Time.frameCount)
            {
                avatarScrollFrame = Time.frameCount;
                avatarScroll = Mathf.SmoothDamp(avatarScroll, avatarScrollTarget, ref avatarScrollVelocity,
                    .12f, Mathf.Infinity, Time.unscaledDeltaTime);
                if (Mathf.Abs(avatarScroll - avatarScrollTarget) < .1f) avatarScroll = avatarScrollTarget;
            }

            Ink.Card(viewport, CircuitStyle.Background, 24);
            GUI.BeginGroup(viewport);
            float columnWidth = (viewport.width - 24) / avatarColumns;
            const float tileSize = AvatarRowHeight - 20;
            for (int i = 0; i < AvatarColors.Length; i++)
            {
                var tile = new Rect((i % avatarColumns + .5f) * columnWidth - tileSize * .5f,
                    10 + (i / avatarColumns) * AvatarRowHeight - avatarScroll, tileSize, tileSize);
                var matrix = Ink.BeginButtonVisual(tile);
                if (i == draftAvatar)
                    Ink.Card(new Rect(tile.x - 7, tile.y - 7, tile.width + 14, tile.height + 14),
                        CircuitStyle.Beige ? CircuitStyle.Success : Ink.Hex("39B56A"), tile.width * .21f + 7);
                DrawProfileAvatar(tile, i);
                GUI.matrix = matrix;
                if (Ink.HitButton(tile, new GUIContent(string.Empty, "Avatar " + (i + 1)), GUIStyle.none))
                    draftAvatar = i;
            }
            GUI.EndGroup();

            if (maxScroll > 0)
            {
                const float thumbHeight = 77;
                var thumb = new Rect(viewport.xMax - 17,
                    viewport.y + 11 + (viewport.height - thumbHeight - 22) * (avatarScroll / maxScroll), 7, thumbHeight);
                Ink.Card(thumb, Ink.WithAlpha(FG, .42f), 4);
            }
        }

        void OpenProfileRename()
        {
            renameInput = draftProfileName;
            renameError = "";
            renameOpen = true;
            renameStartedAt = Time.unscaledTime;
            Ink.CancelButtonAnimation();
            if (TouchScreenKeyboard.isSupported) OpenProfileKeyboard();
            else focusProfileName = true;
        }

        void OpenProfileKeyboard()
        {
            profileKeyboard = TouchScreenKeyboard.Open(renameInput, TouchScreenKeyboardType.Default,
                false, false, false, false, "Up to 10 characters");
            focusProfileName = profileKeyboard != null;
        }

        void CloseProfileRename()
        {
            CloseProfileKeyboard();
            renameOpen = focusProfileName = false;
        }

        void CloseProfileKeyboard()
        {
            if (profileKeyboard == null) return;
            profileKeyboard.active = false;
            profileKeyboard = null;
        }

        void DrawProfileRename()
        {
            var e = Event.current;
            bool submit = e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == ProfileNameControl &&
                (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (submit) e.Use();
            DrawOverlayShade(.40f);
            Ink.Card(new Rect(150, 335, 780, 440), CircuitStyle.Panel, 36);
            Ink.TextAt(new Rect(188, 369, 704, 76), "Change name", 50, FG, TextAnchor.MiddleCenter, true);
            var field = new Rect(205, 466, 670, 92);
            DrawInsetNameFrame(field);
            var input = new Rect(field.x + 20, field.y, field.width - 40, field.height);
            if (TouchScreenKeyboard.isSupported)
            {
                if (profileKeyboard != null)
                {
                    var status = profileKeyboard.status;
                    if (status != TouchScreenKeyboard.Status.Canceled)
                    {
                        string typed = profileKeyboard.text;
                        renameInput = ProfileNames.Truncate(typed);
                        if (status == TouchScreenKeyboard.Status.Visible && renameInput != typed)
                            profileKeyboard.text = renameInput;
                    }
                    if (focusProfileName && status == TouchScreenKeyboard.Status.Visible && profileKeyboard.canSetSelection)
                    {
                        profileKeyboard.selection = new RangeInt(renameInput.Length, 0);
                        focusProfileName = false;
                    }
                    if (status == TouchScreenKeyboard.Status.Done)
                    {
                        ApplyProfileRename();
                        if (!renameOpen) return;
                    }
                    else if (status != TouchScreenKeyboard.Status.Visible)
                        CloseProfileKeyboard();
                }
                DrawMobileRenameText(input);
                if (Ink.HitButton(field, new GUIContent(string.Empty, "Enter a new name"), GUIStyle.none) &&
                    profileKeyboard == null)
                    OpenProfileKeyboard();
            }
            else
            {
                if (profileNameStyle == null)
                    profileNameStyle = new GUIStyle(GUIStyle.none)
                    {
                        font = Ink.RegularFont, fontSize = 38, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip
                    };
                profileNameStyle.normal.textColor = FG;
                profileNameStyle.focused.textColor = FG;
                GUI.SetNextControlName(ProfileNameControl);
                renameInput = ProfileNames.Truncate(GUI.TextField(input, renameInput, profileNameStyle));
                if (focusProfileName && Event.current.type == EventType.Repaint)
                {
                    GUI.FocusControl(ProfileNameControl);
                    if (GUIUtility.keyboardControl != 0)
                    {
                        var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                        editor.cursorIndex = editor.selectIndex = renameInput.Length;
                    }
                    focusProfileName = false;
                }
            }

            if (!string.IsNullOrEmpty(renameError))
                Ink.TextAt(new Rect(205, 570, 670, 45), renameError, 26, Ink.Red, TextAnchor.MiddleCenter);
            if (Ink.Button(new Rect(205, 635, 245, 84), "Cancel", CircuitStyle.Background, FG, 32))
            {
                CloseProfileRename();
                return;
            }
            if (Ink.Button(new Rect(474, 635, 401, 84), "Apply", CircuitStyle.Accent, Color.white, 36) || submit)
                ApplyProfileRename();
        }

        void DrawMobileRenameText(Rect input)
        {
            bool editing = profileKeyboard != null && profileKeyboard.status == TouchScreenKeyboard.Status.Visible;
            string value = editing ? renameInput : ProfileNames.Normalize(renameInput);
            int cursor = editing && !focusProfileName && profileKeyboard.canGetSelection
                ? Mathf.Clamp(profileKeyboard.selection.end, 0, value.Length) : value.Length;
            float caretX = Ink.Measure(value.Substring(0, cursor), 38).x;
            float scroll = Mathf.Max(0, caretX - input.width + 5);
            GUI.BeginGroup(input);
            Ink.TextAt(new Rect(-scroll, 0, Mathf.Max(input.width + scroll, Ink.Measure(value, 38).x + 8),
                input.height), value, 38, FG, TextAnchor.MiddleLeft);
            if (editing && Mathf.Repeat(Time.unscaledTime, 1f) < .7f)
                Ink.Rect(new Rect(caretX - scroll, (input.height - 43) * .5f, 3, 43), FG);
            GUI.EndGroup();
        }

        void ApplyProfileRename()
        {
            CloseProfileKeyboard();
            string name = ProfileNames.Normalize(renameInput);
            if (name.Length == 0)
            {
                renameError = "Enter a name to continue.";
                return;
            }
            draftProfileName = name;
            profileError = "";
            if (GUI.GetNameOfFocusedControl() == ProfileNameControl) GUI.FocusControl(null);
            CloseProfileRename();
        }

        static void DrawProfileAvatar(Rect tile, int index)
        {
            index = Mathf.Clamp(index, 0, AvatarColors.Length - 1);
            var background = Ink.Hex(AvatarColors[index]);
            var face = index % 2 == 0 ? Ink.Hex("FFF0CB") : CircuitStyle.Beige ? Ink.Hex("F9E0BF") : Ink.Hex("ECF5F2");
            var shadow = Color.Lerp(background, Color.black, .55f);
            Ink.Card(tile, background, tile.width * .21f);
            float unit = tile.width;
            var center = tile.center + Vector2.up * (.07f * unit);
            if (index >= 8)
            {
                DrawExpressionFace(tile.center, unit, index - 8, shadow);
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var ear = center + new Vector2(side * .22f, -.20f) * unit;
                if (index == 1 || index == 5)
                    Ink.Card(new Rect(ear.x - .073f * unit, ear.y - .24f * unit,
                        .146f * unit, .31f * unit), face, .065f * unit);
                else if (index == 2 || index == 4)
                    Ink.Line(ear + new Vector2(side * .08f, -.12f) * unit, ear,
                        .16f * unit, face);
                else
                    Ink.Circle(ear, .115f * unit, face);
            }
            Ink.Circle(center, .285f * unit, face);
            if (index == 3 || index == 6)
            {
                Ink.Circle(center + new Vector2(-.12f, -.035f) * unit, .10f * unit, background);
                Ink.Circle(center + new Vector2(.12f, -.035f) * unit, .10f * unit, background);
            }
            Ink.Circle(center + new Vector2(-.10f, -.025f) * unit, .035f * unit, shadow);
            Ink.Circle(center + new Vector2(.10f, -.025f) * unit, .035f * unit, shadow);
            Ink.Line(center + new Vector2(-.045f, .10f) * unit, center + new Vector2(.045f, .10f) * unit,
                .028f * unit, shadow);
        }

        static void DrawExpressionFace(Vector2 center, float size, int expression, Color ink)
        {
            Vector2 At(float x, float y) => center + new Vector2(x, y) * size;
            void Stroke(float x1, float y1, float x2, float y2)
                => Ink.Line(At(x1, y1), At(x2, y2), .037f * size, ink);
            void Mouth(float x, float y, float bend)
                => Ink.Curve(At(-x, y), At(0, y + bend), At(x, y), .036f * size, ink);

            Ink.Circle(center, size * .34f, Ink.Hex("FFD98B"));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .12f;
                if ((expression == 1 && side > 0) || expression == 5)
                    Stroke(x - .039f, -.064f, x + .039f, -.064f);
                else if (expression == 4)
                    Ink.Card(new Rect(At(x - .075f, -.11f), new Vector2(.15f, .115f) * size),
                        ink, size * .026f);
                else
                    Ink.Circle(At(x, -.061f), size * (expression == 2 ? .045f : .032f), ink);
                if (expression == 6)
                    Stroke(x - side * .045f, -.129f, x + side * .045f, -.172f);
                if (expression == 7)
                    Ink.Heart(new Rect(At(x - .06f, -.15f), new Vector2(.12f, .12f) * size), Ink.Hex("D64463"));
            }

            switch (expression)
            {
                case 0: Mouth(.14f, .06f, .21f); break;
                case 1: Mouth(.095f, .095f, .115f); break;
                case 2: Ink.Circle(At(0, .13f), size * .063f, ink); break;
                case 3: Mouth(.12f, .16f, -.15f); break;
                case 4: Stroke(-.055f, -.065f, .055f, -.065f); Mouth(.10f, .10f, .08f); break;
                case 5: Ink.Circle(At(0, .11f), size * .043f, ink); break;
                case 6: Mouth(.10f, .15f, -.11f); break;
                case 7: Mouth(.10f, .09f, .14f); break;
            }
        }
    }
}
