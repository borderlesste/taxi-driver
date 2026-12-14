#if UNITY_EDITOR
using System;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    /// <summary>Pruebas en memoria. No abren la partida del editor ni escriben en PlayerPrefs.</summary>
    public static class SaveChecks
    {
        public static void Run()
        {
            Check(SaveSystem.TryDecode("", out var first) && first.sound && first.tiltSensitivity == 1f, "inicio");
            Check(!SaveSystem.TryDecode("{", out var bad) && !bad.registered && bad.lessons.Count == 0, "JSON truncado");
            Check(SaveSystem.TryDecode("{\"vehicle\":1}", out var old) && old.vehicle == 1 && old.sound, "campos ausentes");

            var sample = new PlayerData
            {
                registered = true, displayName = "  María Test  ", email = " prueba@example.invalid ",
                vehicle = 2, graphics = 2, controlMode = 1, tiltSensitivity = 1.4f, adsRemoved = true, useConcept = true
            };
            sample.lessons.Add(new LessonRecord { lessonId = "l01", vehicle = 2, bestScore = 95, attempts = 3 });
            sample.certificates.Add("2|2026-01-01");
            sample.certificates.Add("2|2026-01-01|100");
            var saved = Read(sample);
            Check(!old.useConcept && saved.useConcept, "selección del garaje y partida anterior");
            Check(saved.registered && saved.displayName == "María Test" && saved.email == "prueba@example.invalid", "perfil");
            Check(saved.lessons.Count == 1 && saved.lessons[0].attempts == 3 && saved.lessons[0].stars == 3 &&
                saved.certificates.Count == 2 && saved.vehicle == 2 && saved.tiltSensitivity == 1.4f, "datos v1");

            sample.registered = false;
            var guest = Read(sample);
            Check(!guest.registered && guest.displayName == "" && guest.email == "" && guest.adsRemoved &&
                guest.certificates.Count == 2 && guest.lessons.Count == 1, "identidad residual de invitado");
            sample.registered = true;
            foreach (string name in new[] { " ", "A", "<b>Test</b>", "a\nb", new string('x', 81) })
            {
                sample.displayName = name;
                Check(!Read(sample).registered, "nombre inválido");
            }
            sample.displayName = "Test";
            foreach (string mail in new[] { "a@@b.c", "a@.b", "a.b@c", "a b@c.d", "a@b.", "a@b..c", new string('x', 251) + "@b.c" })
            {
                sample.email = mail;
                Check(!Read(sample).registered, "correo inválido");
            }

            sample.vehicle = -1;
            sample.controlMode = 8;
            sample.graphics = 7;
            sample.tiltSensitivity = -2f;
            sample.lessons.Add(new LessonRecord { lessonId = "l01", vehicle = 3, bestScore = 95 });
            sample.certificates.Add("x|2026-01-01");
            sample.certificates.Add("2|2026-02-31|100");
            sample.certificates.Add("2|2026-01-01|900");
            sample.history.Add(new AttemptRecord { lessonId = "l01", score = 101 });
            for (int i = 0; i <= 100; i++) sample.history.Add(new AttemptRecord { lessonId = "l01", score = i });
            var repaired = Read(sample);
            Check(repaired.vehicle == 0 && repaired.graphics == 1 && repaired.controlMode == 0 &&
                repaired.tiltSensitivity == 1f, "preferencias fuera de rango");
            Check(repaired.certificates.Count == 2 && repaired.lessons.Count == 1 && repaired.history.Count == 100 &&
                repaired.history[0].score == 0 && !repaired.history[79].passed && repaired.history[80].passed, "progreso");
            Debug.Log("SaveChecks OK");
        }

        static PlayerData Read(PlayerData source)
        {
            Check(SaveSystem.TryDecode(JsonUtility.ToJson(source), out var result), "lectura v1");
            return result;
        }

        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("SaveChecks: " + name);
        }
    }
}
#endif
