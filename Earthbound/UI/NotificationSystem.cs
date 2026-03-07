using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using EarthBound.Graphics;

namespace EarthBound.UI
{
    public enum NotifIcon { Custom, Error, Warning, Success, Info }

    public class Notification
    {
        public string Title;
        public string Message;
        public NotifIcon IconType;
        public float Timer = 5.0f;
        public float AnimX;
    }

    internal class NotificationSystem
    {
        private List<Notification> activeNotifs = new List<Notification>();
        private EarthBound.Audio.AudioSystem audioRef;

        public void InitAudio(EarthBound.Audio.AudioSystem audio)
        {
            audioRef = audio;
        }

        public void Add(string title, string msg, NotifIcon icon = NotifIcon.Info)
        {
            activeNotifs.Add(new Notification { Title = title, Message = msg, IconType = icon, AnimX = 500f });

            if (audioRef != null)
            {
                string soundFile = "assets/audio/ui/notofication_messange.ogg";
                switch (icon)
                {
                    case NotifIcon.Error: soundFile = "assets/audio/ui/notofication_fail.ogg"; break;
                    case NotifIcon.Success: soundFile = "assets/audio/ui/notofication_true.ogg"; break;
                    case NotifIcon.Warning: soundFile = "assets/audio/ui/notofication_warning.ogg"; break;
                    case NotifIcon.Custom: soundFile = "assets/audio/ui/notofication_messange.ogg"; break; // Можно поменять на true, если хочешь
                }
                audioRef.PlayUISound(soundFile, 1.0f, 1.0f);
            }
        }

        public void UpdateAndRender(float dt, UIRenderer ui, TextRenderer tr, float screenW)
        {
            float width = 340;
            float height = 70;
            float targetX = screenW - width - 60; // Increased padding from right edge
            float startY = 20;

            for (int i = activeNotifs.Count - 1; i >= 0; i--)
            {
                var notif = activeNotifs[i];
                notif.Timer -= dt;

                // Выезд сбоку (справа налево)
                float tX = notif.Timer < 0.5f ? screenW + 50f : targetX;
                notif.AnimX = MathHelper.Lerp(notif.AnimX, tX, dt * 15f);

                float y = startY + (activeNotifs.IndexOf(notif) * (height + 10));

                ui.DrawRect(notif.AnimX, y, width, height, new Vector3(0.05f, 0.05f, 0.08f), 0.85f);
                ui.DrawRect(notif.AnimX, y, 5, height, GetColorForIcon(notif.IconType), 1.0f);

                Texture iconTex = GetTextureForIcon(ui, notif.IconType);
                if (iconTex != null)
                {
                    ui.RenderQuadCustomVerts(new float[] {
                        notif.AnimX + 15, y + 15, 0, 1, 0,
                        notif.AnimX + 55, y + 15, 1, 1, 0,
                        notif.AnimX + 55, y + 55, 1, 0, 0,
                        notif.AnimX + 15, y + 55, 0, 0, 0
                    }, iconTex, Vector3.One, 1.0f);
                }

                tr.UpdateText(notif.Title);
                tr.Render(notif.AnimX + 65, y + 10, 0.45f, ui.GetProjection());

                tr.UpdateText(notif.Message);
                tr.Render(notif.AnimX + 65, y + 35, 0.35f, ui.GetProjection());

                if (notif.Timer <= -0.5f) activeNotifs.RemoveAt(i);
            }
        }

        private Vector3 GetColorForIcon(NotifIcon icon)
        {
            switch (icon)
            {
                case NotifIcon.Error: return new Vector3(0.9f, 0.2f, 0.2f);
                case NotifIcon.Success: return new Vector3(0.2f, 0.9f, 0.2f);
                case NotifIcon.Warning: return new Vector3(0.9f, 0.8f, 0.2f);
                case NotifIcon.Custom: return new Vector3(0.6f, 0.2f, 0.9f);
                default: return new Vector3(0.2f, 0.6f, 0.9f);
            }
        }

        private Texture GetTextureForIcon(UIRenderer ui, NotifIcon icon)
        {
            switch (icon)
            {
                case NotifIcon.Custom: return ui.TexNotifCustom;
                case NotifIcon.Error: return ui.TexNotifError;
                case NotifIcon.Success: return ui.TexNotifSuccess;
                case NotifIcon.Warning: return ui.TexNotifWarning;
                default: return ui.TexNotifInfo;
            }
        }
    }
}