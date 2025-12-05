using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace KukasautoVegleges
{
    internal class Program
    {
        static Random veletlen = new Random(12345);

        static void Main(string[] args)
        {
            Console.WriteLine("========== KUKÁSAUTÓ TSP ==========");

            // 1. BEOLVASÁS: Közvetlenül a fájlból a mátrixba
            Console.WriteLine("[1/3] Gráf betöltése...");
            float[,] matrix = BeolvasAszimmetrikusMatrix("graf.txt", out List<int> csucsok);

            // 2. MOHÓ KEZDÉS
            Console.WriteLine("[2/3] Kezdeti útvonal generálása...");
            List<int> utvonal = MohoKezdes(csucsok, matrix);
            float startHossz = SzamolUtHossz(utvonal, matrix);
            Console.WriteLine($"      -> Start hossz: {startHossz:F2}");

            // 3. ILS FUTTATÁS
            Console.WriteLine("[3/3] Optimalizálás (ILS + Aszimmetrikus 2-Opt)...");
            utvonal = ILS_Futtatas(utvonal, matrix, 2000);

            // EREDMÉNY
            KiirEredmeny(utvonal, matrix);

            Console.WriteLine("\nNyomj egy gombot a kilépéshez...");
            Console.ReadKey();
        }

        // ILS LOGIKA
        static List<int> ILS_Futtatas(List<int> ut, float[,] matrix, int iteraciosSzam)
        {
            List<int> jelenlegi = AszimmetrikusKettoOpt(ut, matrix);
            float jelenlegiHossz = SzamolUtHossz(jelenlegi, matrix);

            List<int> legjobb = new List<int>(jelenlegi);
            float legjobbHossz = jelenlegiHossz;

            double startHomerseklet = 350.0;
            double homerseklet = startHomerseklet;

            double hutesiUtem = 0.99;

            int utolsoJavulasOta = 0; // Számláló a pangáshoz

            Console.WriteLine($"   -> Start paraméterek: Hőm={startHomerseklet}, Ütem={hutesiUtem}");

            for (int iteracio = 0; iteracio < iteraciosSzam; iteracio++)
            {
                // Perturbáció (Rúgás)
                List<int> jelolt = DoubleBridgeKick(jelenlegi);

                // Lokális keresés (2-Opt)
                jelolt = AszimmetrikusKettoOpt(jelolt, matrix);

                float jeloltHossz = SzamolUtHossz(jelolt, matrix);

                // Elfogadási kritérium
                float delta = jeloltHossz - jelenlegiHossz;

                // Ha jobb, vagy a szerencse/hőmérséklet engedi
                if (delta < 0 || veletlen.NextDouble() < Math.Exp(-delta / homerseklet))
                {
                    jelenlegi = new List<int>(jelolt);
                    jelenlegiHossz = jeloltHossz;

                    // Ha ez az eddigi legnagyobb rekord
                    if (jelenlegiHossz < legjobbHossz)
                    {
                        legjobb = new List<int>(jelenlegi);
                        legjobbHossz = jelenlegiHossz;

                        utolsoJavulasOta = 0;
                        Console.WriteLine($"   -> Új rekord: {legjobbHossz:F2} (Iter: {iteracio + 1}, Hőm: {homerseklet:F2})");
                    }
                }

                utolsoJavulasOta++;

                // Ha 150 kör óta nem találtunk rekordot -> RESET
                if (utolsoJavulasOta > 150)
                {
                    // 1. Visszaugrunk a valaha volt legjobbhoz
                    jelenlegi = new List<int>(legjobb);
                    jelenlegiHossz = legjobbHossz;

                    // 2. Újra nagy hőmérséklet (nagyobb eséllyel fogad el rosszabbat)
                    homerseklet = startHomerseklet * 0.5;

                    // 3. Nullázzuk a számlálót
                    utolsoJavulasOta = 0;
                }

                //HŰTÉS
                homerseklet *= hutesiUtem;

                // Biztonsági minimum, hogy ne legyen 0-val osztás
                if (homerseklet < 0.1) homerseklet = 0.1;
            }

            Console.WriteLine($"   -> Összes iteráció: {iteraciosSzam}");
            return legjobb;
        }

        // --- ASZIMMETRIKUS 2-OPT ---
        // Mivel 1->2 != 2->1, a "gyors delta" számítás nem működik jól.
        // Helyette: Megfordítjuk fizikailag -> Kiszámoljuk az egészet -> Ha rosszabb, visszacsináljuk.
        static List<int> AszimmetrikusKettoOpt(List<int> ut, float[,] matrix)
        {
            List<int> legjobbLista = new List<int>(ut);
            float legjobbKoltseg = SzamolUtHossz(legjobbLista, matrix);
            bool javult = true;
            int meret = ut.Count;

            while (javult)
            {
                javult = false;
                for (int i = 0; i < meret - 2; i++)
                {
                    for (int j = i + 1; j < meret - 1; j++)
                    {
                        legjobbLista.Reverse(i + 1, j - i);

                        float ujKoltseg = SzamolUtHossz(legjobbLista, matrix);

                        if (ujKoltseg < legjobbKoltseg - 0.01f)
                        {
                            legjobbKoltseg = ujKoltseg;
                            javult = true;
                            goto NextIter;
                        }
                        else
                        {
                            legjobbLista.Reverse(i + 1, j - i);
                        }
                    }
                }
            NextIter:;
            }
            return legjobbLista;
        }

        // SEGÉDFÜGGVÉNYEK

        static List<int> DoubleBridgeKick(List<int> ut)
        {
            int meret = ut.Count;
            if (meret < 8) return new List<int>(ut);

            int p1 = veletlen.Next(1, meret / 4);
            int p2 = veletlen.Next(p1 + 1, meret / 2);
            int p3 = veletlen.Next(p2 + 1, 3 * meret / 4);

            List<int> eredmeny = new List<int>();
            eredmeny.AddRange(ut.GetRange(0, p1));             // A
            eredmeny.AddRange(ut.GetRange(p3, meret - p3));    // D
            eredmeny.AddRange(ut.GetRange(p2, p3 - p2));       // C
            eredmeny.AddRange(ut.GetRange(p1, p2 - p1));       // B
            return eredmeny;
        }

        static List<int> MohoKezdes(List<int> csucsok, float[,] matrix)
        {
            // Mindig az 1-es csúcsról indulunk a kukástelep miatt
            List<int> ut = new List<int> { 1 };
            HashSet<int> nemLatogatottak = new HashSet<int>(csucsok);
            nemLatogatottak.Remove(1);

            int aktualis = 1;

            while (nemLatogatottak.Count > 0)
            {
                int kovetkezo = -1;
                float minTav = float.MaxValue;

                foreach (int csucs in nemLatogatottak)
                {
                    float tav = matrix[aktualis, csucs];
                    if (tav < minTav)
                    {
                        minTav = tav;
                        kovetkezo = csucs;
                    }
                }

                if (kovetkezo == -1) break;

                ut.Add(kovetkezo);
                nemLatogatottak.Remove(kovetkezo);
                aktualis = kovetkezo;
            }
            return ut;
        }

        static float SzamolUtHossz(List<int> ut, float[,] matrix)
        {
            float sum = 0;
            for (int i = 0; i < ut.Count - 1; i++)
            {
                sum += matrix[ut[i], ut[i + 1]];
            }
            // Kör bezárása: Utolsó -> Első
            sum += matrix[ut.Last(), ut[0]];
            return sum;
        }

        static float[,] BeolvasAszimmetrikusMatrix(string path, out List<int> csucsok)
        {
            string[] sorok = File.ReadAllLines(path);
            List<(int u, int v, float w)> ideiglenesElek = new List<(int u, int v, float w)>();
            HashSet<int> csucsHalmaz = new HashSet<int>();

            foreach (string sor in sorok)
            {
                if (string.IsNullOrWhiteSpace(sor)) continue;
                string[] mezok = sor.Split(';');
                if (mezok.Length < 3) continue;

                int u = int.Parse(mezok[0]);
                int v = int.Parse(mezok[1]);
                float w = float.Parse(mezok[2]);

                ideiglenesElek.Add((u, v, w));
                csucsHalmaz.Add(u);
                csucsHalmaz.Add(v);
            }

            csucsok = csucsHalmaz.OrderBy(x => x).ToList();
            int maxId = csucsok.Max();
            float[,] m = new float[maxId + 1, maxId + 1];

            for (int i = 0; i <= maxId; i++)
                for (int j = 0; j <= maxId; j++)
                {
                    m[i, j] = (i == j) ? 0 : 10000000f;
                }

            foreach (var e in ideiglenesElek)
            {
                m[e.u, e.v] = e.w;
            }
            return m;
        }

        static void KiirEredmeny(List<int> ut, float[,] matrix)
        {
            // Forgatás, hogy 1-essel kezdődjön a kiírás
            int startIdx = ut.IndexOf(1);
            List<int> vegsoUt = new List<int>();
            if (startIdx != -1)
            {
                vegsoUt.AddRange(ut.GetRange(startIdx, ut.Count - startIdx));
                vegsoUt.AddRange(ut.GetRange(0, startIdx));
            }
            else
            {
                vegsoUt = new List<int>(ut);
            }

            Console.WriteLine("\n================ VÉGEREDMÉNY ================");
            float vegsoHossz = SzamolUtHossz(vegsoUt, matrix);
            Console.WriteLine($"TELJES KÖRÚT HOSSZA: {vegsoHossz:F2}");

            // Kiírás számokkal
            Console.WriteLine("Útvonal (azonosítók):");
            Console.WriteLine(string.Join(" -> ", vegsoUt) + " -> " + vegsoUt[0]);

            // Szegmensek távolságai (számok alapján)
            Console.WriteLine("Szegmensek távolságai:");
            for (int i = 0; i < vegsoUt.Count - 1; i++)
            {
                int a = vegsoUt[i];
                int b = vegsoUt[i + 1];
                float tav = matrix[a, b];
                Console.WriteLine($"  {a} -> {b}: {tav:F2}");
            }
            int last = vegsoUt.Last();
            int first = vegsoUt[0];
            float lastTav = matrix[last, first];
            Console.WriteLine($"  {last} -> {first}: {lastTav:F2}");

            // Kiírás fájlba
            StreamWriter sw = new StreamWriter("eredmeny.txt");
            sw.WriteLine(string.Join(";", vegsoUt) + ";1");
            sw.Close();

            string cimekPath = "cimek.txt";
            if (File.Exists(cimekPath))
            {
                Dictionary<int, string> cimek = new Dictionary<int, string>();
                foreach (var line in File.ReadAllLines(cimekPath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split(';', 2);
                    if (parts.Length < 2) continue;
                    if (int.TryParse(parts[0].Trim(), out int id))
                    {
                        cimek[id] = parts[1].Trim();
                    }
                }

                List<string> vegsoUtNevek = vegsoUt.Select(id => cimek.TryGetValue(id, out var n) ? n : id.ToString()).ToList();
                string firstName = cimek.TryGetValue(vegsoUt[0], out var fn) ? fn : vegsoUt[0].ToString();

                Console.WriteLine("\nÚtvonal (címek):");
                Console.WriteLine(string.Join(" -> ", vegsoUtNevek) + " -> " + firstName);

                try
                {
                    using (var swc = new StreamWriter("eredmeny_cimek.txt"))
                    {
                        swc.WriteLine(string.Join(";", vegsoUtNevek) + ";" + firstName);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Figyelmeztetés: nem sikerült írni az eredmeny_cimek.txt fájlt: {ex.Message}");
                }
            }

            Console.WriteLine("=============================================");
        }
    }
}