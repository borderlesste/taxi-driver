using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public enum VehicleKind { CarAutomatic = 0, CarManual = 1, Motorcycle = 2 }
    public enum ControlMode { TouchWheel = 0, Tilt = 1 }
    public enum GraphicsQuality { Low = 0, Medium = 1, High = 2 }

    [Serializable]
    public class LessonRecord
    {
        public string lessonId;
        public int vehicle;
        public int bestScore;
        public int stars;
        public int attempts;
    }

    [Serializable]
    public class AttemptRecord
    {
        public string lessonId;
        public int vehicle;
        public int score;
        public bool passed;
        public string dateIso;
    }

    /// <summary>Datos locales del jugador. La cuenta es opcional: sin registro todo se guarda en el teléfono.</summary>
    [Serializable]
    public class PlayerData
    {
        public int version = 1;
        public bool onboardingDone;
        public string language = "";          // "es" o "en"; vacío = idioma del sistema
        public string displayName = "";
        public string email = "";
        public bool registered;
        public int vehicle = (int)VehicleKind.CarAutomatic;
        public int controlMode = (int)ControlMode.TouchWheel;
        public int graphics = (int)GraphicsQuality.Medium;
        public float tiltSensitivity = 1f;
        public bool sound = true;
        public bool vibration = true;
        public bool metricUnits = true;
        public bool adsRemoved;
        public string lastPlayDate = "";
        public int streakDays;
        public List<LessonRecord> lessons = new List<LessonRecord>();
        public List<AttemptRecord> history = new List<AttemptRecord>();
        public List<string> certificates = new List<string>(); // "vehiculo|fecha"
    }

    public static class SaveSystem
    {
        const string Key = "taxidriver.player.v1";
        public static PlayerData Data { get; private set; }

        public static void Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { Data = JsonUtility.FromJson<PlayerData>(json); }
                catch (Exception e) { Debug.LogWarning("Datos guardados dañados, se reinician: " + e.Message); }
            }
            if (Data == null) Data = new PlayerData();
            if (Data.lessons == null) Data.lessons = new List<LessonRecord>();
            if (Data.history == null) Data.history = new List<AttemptRecord>();
            if (Data.certificates == null) Data.certificates = new List<string>();
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            bool ads = Data != null && Data.adsRemoved; // la compra no se pierde al borrar progreso
            Data = new PlayerData { adsRemoved = ads };
            Save();
        }

        public static VehicleKind Vehicle => (VehicleKind)Data.vehicle;

        public static LessonRecord GetRecord(string lessonId, VehicleKind v)
        {
            foreach (var r in Data.lessons)
                if (r.lessonId == lessonId && r.vehicle == (int)v) return r;
            return null;
        }

        public static int StarsFor(int score) => score >= 95 ? 3 : score >= 88 ? 2 : score >= LessonCatalog.PassScore ? 1 : 0;

        public static void RecordAttempt(string lessonId, VehicleKind v, int score)
        {
            var r = GetRecord(lessonId, v);
            if (r == null) { r = new LessonRecord { lessonId = lessonId, vehicle = (int)v }; Data.lessons.Add(r); }
            r.attempts++;
            if (score > r.bestScore) r.bestScore = score;
            r.stars = Mathf.Max(r.stars, StarsFor(score));
            Data.history.Insert(0, new AttemptRecord
            {
                lessonId = lessonId, vehicle = (int)v, score = score,
                passed = score >= LessonCatalog.PassScore, dateIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
            });
            if (Data.history.Count > 100) Data.history.RemoveRange(100, Data.history.Count - 100);
            TouchStreak();
            Save();
        }

        public static void TouchStreak()
        {
            var today = DateTime.Now.Date;
            if (DateTime.TryParse(Data.lastPlayDate, out var last))
            {
                var diff = (today - last.Date).Days;
                if (diff == 1) Data.streakDays++;
                else if (diff > 1) Data.streakDays = 1;
                else if (Data.streakDays == 0) Data.streakDays = 1;
            }
            else Data.streakDays = 1;
            Data.lastPlayDate = today.ToString("yyyy-MM-dd");
        }

        public static int TotalStars(VehicleKind v)
        {
            int s = 0;
            foreach (var r in Data.lessons) if (r.vehicle == (int)v) s += r.stars;
            return s;
        }

        public static bool IsPassed(string lessonId, VehicleKind v)
        {
            var r = GetRecord(lessonId, v);
            return r != null && r.bestScore >= LessonCatalog.PassScore;
        }
    }
}
