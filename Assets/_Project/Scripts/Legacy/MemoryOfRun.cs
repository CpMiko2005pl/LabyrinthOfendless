using System;
using UnityEngine;

namespace LabyrinthOfEndless.Legacy
{
    [Serializable]
    public sealed class MemoryOfRun
    {
        private static readonly string[] Notes =
        {
            "Siódmy raz mijam tę samą studnię. Za każdym razem wisi nad nią dłuższy sznur.",
            "Mama mówiła, że gdy się zgubię, mam czekać w jednym miejscu. Czekam.",
            "Przez szczelinę w murze widzę własne plecy.",
            "Za bramą ktoś pogwizduje kołysankę. Zna nawet tę zwrotkę, którą wymyśliłem.",
            "Wczoraj na wieży paliły się dwa światła. Dzisiaj jedno. Może ktoś wrócił do domu.",
            "Przy ognisku było ciepło. Przez chwilę mogłem udawać, że jesteśmy na biwaku.",
            "Zostawiam ci to, czego nie zdążyłem zużyć. Idź dalej.",
            "Na dnie cysterny są gwiazdy. Nie ruszają się, nawet gdy poruszam wodą.",
            "Śnił mi się sufit. Zwyczajny biały sufit z pęknięciem nad oknem.",
            "Kiedy robi się cicho, słyszę, jak po drugiej stronie muru ktoś liczy moje kroki.",
            "Narysowałem Latarnię z pamięci. Teraz widzę, że wcale nie ma okien.",
            "Nie pamiętam już twarzy brata. Pamiętam tylko, jak wiązał buty.",
            "W ogrodzie znalazłem jabłoń. Ktoś wyrył na niej jutrzejszą datę.",
            "Mówiłem dziś do kruka. Został ze mną aż do zmroku.",
            "Jeśli spotkasz dziewczynę w zielonym płaszczu, powiedz jej, że czekałem.",
            "Wróciłem po tę kartkę. Pismo jest moje, ale nie pamiętam tych słów."
        };

        [SerializeField] private int _version;
        [SerializeField] private float _depth;
        [SerializeField] private int _rounds;
        [SerializeField] private int _bandages;
        [SerializeField] private int _note;

        public float Depth => _depth;
        public int Rounds => _rounds;
        public int Bandages => _bandages;
        public string Note => Notes[_note];

        public MemoryOfRun(float depth, int rounds, int bandages, int seed)
        {
            _version = 1;
            _depth = Mathf.Max(0, depth);
            _rounds = Mathf.Clamp(rounds / 2, 0, 6);
            _bandages = Mathf.Clamp(bandages, 0, 1);
            _note = (int)((uint)seed % Notes.Length);
        }

        public static MemoryOfRun Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var data = JsonUtility.FromJson<MemoryOfRun>(json);
                return data != null && data._version == 1 && data._depth >= 0 && !float.IsInfinity(data._depth) &&
                    data._rounds >= 0 && data._rounds <= 6 && data._bandages >= 0 && data._bandages <= 1 &&
                    (uint)data._note < Notes.Length ? data : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public void Take(int rounds, bool bandage)
        {
            _rounds -= Mathf.Clamp(rounds, 0, _rounds);
            if (bandage) _bandages = 0;
        }
    }
}
