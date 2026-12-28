using System;
using System.Collections.Generic;
using System.Reflection;
using InnerNet;
using UnityEngine;

namespace AccountGrabber;

public sealed class TouchOverlay : MonoBehaviour
{
    private enum Kind { Unknown, Steam, Epic, Itch, Mobile }

    private sealed class Hit
    {
        internal string Name = "";
        internal Kind Kind;
        internal string AccountId = "";
        internal string FriendCode = "";
        internal string Puid = "";
        internal string Url = "";
    }

    private static readonly List<Hit> hits = new();

    private Rect button = new Rect(24f, 180f, 56f, 56f);
    private Rect window = new Rect(96f, 120f, 560f, 430f);

    private bool open;
    private bool dragging;
    private float dragOffsetX;
    private float dragOffsetY;
    private float draggedDistance;

    private Vector2 scroll;
    private string status = "Tap to open in a lobby.";

    private float nextRefresh;

    private GUIStyle buttonStyle;
    private GUIStyle rowStyle;
    private GUIStyle smallStyle;

    private GUI.WindowFunction windowFn;

    private void Awake()
    {
        windowFn = DrawWindow;
    }

    private void Update()
    {
        if (!open || Time.unscaledTime < nextRefresh)
            return;

        nextRefresh = Time.unscaledTime + 1f;
        Refresh();
    }

    private void OnGUI()
    {
        EnsureStyles();
        HandleButton();

        GUI.Button(button, "AG", buttonStyle);

        if (open)
            window = GUI.Window(0x4C41, window, windowFn, "Account Grabber");
    }

    private void EnsureStyles()
    {
        if (buttonStyle != null)
            return;

        float size = Mathf.Clamp(Screen.width * 0.075f, 44f, 84f);

        button.width = size;
        button.height = size;

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.RoundToInt(size * 0.34f),
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };

        rowStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            richText = true
        };

        smallStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11
        };
    }

    private void HandleButton()
    {
        Event e = Event.current;

        switch (e.type)
        {
            case EventType.MouseDown:
                if (!button.Contains(e.mousePosition))
                    return;

                dragging = true;
                draggedDistance = 0f;
                dragOffsetX = e.mousePosition.x - button.x;
                dragOffsetY = e.mousePosition.y - button.y;
                e.Use();
                break;

            case EventType.MouseDrag:
                if (!dragging)
                    return;

                draggedDistance += e.delta.magnitude;

                button.x = Mathf.Clamp(
                    e.mousePosition.x - dragOffsetX,
                    0f,
                    Screen.width - button.width);

                button.y = Mathf.Clamp(
                    e.mousePosition.y - dragOffsetY,
                    0f,
                    Screen.height - button.height);

                e.Use();
                break;

            case EventType.MouseUp:
                if (!dragging)
                    return;

                dragging = false;

                if (draggedDistance < 14f)
                    Toggle();

                e.Use();
                break;
        }
    }

    private void Toggle()
    {
        open = !open;

        if (open)
            Refresh();
    }

    private static string ReadString(object obj, params string[] names)
    {
        if (obj == null)
            return "";

        Type type = obj.GetType();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;

        foreach (string name in names)
        {
            PropertyInfo prop = type.GetProperty(name, flags);
            if (prop != null && prop.GetIndexParameters().Length == 0)
            {
                object val = prop.GetValue(obj);
                if (val != null)
                {
                    string s = val.ToString();
                    if (!string.IsNullOrEmpty(s))
                        return s;
                }
            }

            FieldInfo field = type.GetField(name, flags);
            if (field != null)
            {
                object val = field.GetValue(obj);
                if (val != null)
                {
                    string s = val.ToString();
                    if (!string.IsNullOrEmpty(s))
                        return s;
                }
            }
        }

        return "";
    }

    private void Refresh()
    {
        hits.Clear();

        AmongUsClient client = AmongUsClient.Instance;

        if (client == null || !client.AmConnected)
        {
            status = "Not connected.";
            return;
        }

        int found = 0;

        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
        {
            if (player == null || player.Data == null)
                continue;

            var data = client.GetClient(player.OwnerId);

            if (data == null)
                continue;

            var platform = data.PlatformData;

            string name = player.Data.PlayerName ?? "?";
            string platformName = "";
            string platformEnum = "";
            string accountId = "";
            string friendCode = data.FriendCode ?? "";
            string puid = ReadString(data, "ProductUserId", "Puid");

            if (platform != null)
            {
                platformName = platform.PlatformName ?? "";
                platformEnum = ReadString(platform, "Platform");
                accountId = ReadString(platform, "AccountId", "PlatformId", "XboxPlatformId", "PsnPlatformId");

                if (friendCode.Length == 0)
                    friendCode = ReadString(platform, "FriendCode");

                if (puid.Length == 0)
                    puid = ReadString(platform, "ProductUserId", "Puid");
            }

            string tag = (platformName + "|" + platformEnum + "|" + platform).ToLowerInvariant();

            Kind kind = Kind.Unknown;

            if (tag.Contains("steam"))
                kind = Kind.Steam;
            else if (tag.Contains("epic"))
                kind = Kind.Epic;
            else if (tag.Contains("itch"))
                kind = Kind.Itch;
            else if (tag.Contains("android") || tag.Contains("ios"))
                kind = Kind.Mobile;

            string url = BuildUrl(kind, accountId);

            hits.Add(new Hit
            {
                Name = name,
                Kind = kind,
                AccountId = accountId,
                FriendCode = friendCode,
                Puid = puid,
                Url = url
            });

            if (url.Length > 0)
                found++;
        }

        status = found > 0
            ? $"{found} profile link(s) resolved out of {hits.Count} client(s)."
            : $"No links resolved across {hits.Count} client(s).";
    }

    private static string BuildUrl(Kind kind, string accountId)
    {
        if (string.IsNullOrEmpty(accountId))
            return "";

        switch (kind)
        {
            case Kind.Steam:
                return "https://steamcommunity.com/profiles/" + accountId;

            case Kind.Epic:
                return "https://store.epicgames.com/en-US/u/" + accountId;

            case Kind.Itch:
                return "https://itch.io/profile/" + accountId;

            default:
                return "";
        }
    }

    private void DrawWindow(int id)
    {
        GUI.Label(new Rect(12f, 22f, 420f, 20f), status, smallStyle);

        if (GUI.Button(new Rect(444f, 20f, 100f, 24f), "Refresh"))
            Refresh();

        Rect view = new Rect(8f, 50f, 544f, 330f);

        Rect content = new Rect(
            0f, 0f, 528f,
            Mathf.Max(360f, hits.Count * 52f));

        scroll = GUI.BeginScrollView(view, scroll, content);

        float y = 0f;

        foreach (Hit hit in hits)
        {
            GUI.Label(
                new Rect(6f, y, 500f, 18f),
                $"{hit.Name}  <color=#888888>{hit.Kind}</color>",
                rowStyle);

            string line = hit.Url.Length > 0
                ? hit.Url
                : hit.FriendCode.Length > 0
                    ? "fc " + hit.FriendCode
                    : hit.Puid.Length > 0
                        ? hit.Puid
                        : "no identity";

            GUI.Label(new Rect(6f, y + 18f, 380f, 16f), line, smallStyle);

            if (hit.Url.Length > 0)
            {
                if (GUI.Button(new Rect(392f, y + 16f, 62f, 20f), "Copy"))
                    GUIUtility.systemCopyBuffer = hit.Url;

                if (GUI.Button(new Rect(458f, y + 16f, 62f, 20f), "Open"))
                    Application.OpenURL(hit.Url);
            }

            y += 52f;
        }

        GUI.EndScrollView();
        GUI.DragWindow(new Rect(0f, 0f, 544f, 20f));
    }
}
