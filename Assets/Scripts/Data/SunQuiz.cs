using System;

namespace SolarSystemAR
{
    public enum SunQuizKind { Closest, Farthest, Ordinal }
    public enum SunQuizVerdict { NotAPlanet, Correct, TooClose, TooFar }
    public enum SunQuizPhase { NeedSun, Asking, Correct, Wrong, Revealed, Finished }

    /// 一道「离太阳多远」的题：答案就是从太阳往外数的第 ordinal 颗行星。
    public struct SunQuizQuestion
    {
        public SunQuizKind kind;
        public int ordinal; // 1 = 水星 … 8 = 海王星

        public string AnswerId => SunQuiz.Order[ordinal - 1];
    }

    /// 谜题模式题库：先放太阳卡，再放一张行星卡作答。
    public static class SunQuiz
    {
        /// 由近到远的行星顺序（与 PlanetData 的 id 一致）。
        public static readonly string[] Order =
            { "mercury", "venus", "earth", "mars", "jupiter", "saturn", "uranus", "neptune" };

        public const int QuestionsPerGame = 3;
        public const int AttemptsPerQuestion = 2;

        /// 1..8；不是八大行星（太阳、太阳系卡）时返回 0。
        public static int Position(string id) => Array.IndexOf(Order, id) + 1;

        /// 太阳和海王星共用一张双面卡。保留八大行星数据，出题只用前七颗。
        public static SunQuizQuestion[] NewGame()
        {
            return new[]
            {
                new SunQuizQuestion { kind = SunQuizKind.Closest, ordinal = 1 },
                new SunQuizQuestion { kind = SunQuizKind.Farthest, ordinal = Position("uranus") },
                new SunQuizQuestion { kind = SunQuizKind.Farthest, ordinal = Position("saturn") }
            };
        }

        public static SunQuizVerdict Judge(SunQuizQuestion question, string planetId)
        {
            int position = Position(planetId);
            if (position == 0) return SunQuizVerdict.NotAPlanet;
            if (position == question.ordinal) return SunQuizVerdict.Correct;
            return position < question.ordinal ? SunQuizVerdict.TooClose : SunQuizVerdict.TooFar;
        }

        public static string Question(SunQuizQuestion question)
        {
            switch (question.kind)
            {
                case SunQuizKind.Closest: return "Which planet is CLOSEST to the Sun?";
                case SunQuizKind.Farthest:
                    int rank = Order.Length - question.ordinal + 1;
                    return rank == 1 ? "Which planet is FARTHEST from the Sun?"
                        : $"Which planet is {OrdinalWord(rank)} FARTHEST from the Sun?";
                default: return $"Which planet is {OrdinalWord(question.ordinal)} from the Sun?";
            }
        }

        /// 答错时的方向提示：告诉访客该往里找还是往外找。
        public static string Hint(SunQuizVerdict verdict, string guessName)
        {
            switch (verdict)
            {
                case SunQuizVerdict.TooClose: return $"{guessName} is too close to the Sun.\nTry a planet farther out.";
                case SunQuizVerdict.TooFar: return $"{guessName} is too far from the Sun.\nTry a planet closer in.";
                default: return "";
            }
        }

        /// 揭晓答案后的一句科普，距离与 PlanetStats 一致。
        public static string Explanation(string planetId)
        {
            switch (planetId)
            {
                case "mercury": return "Mercury orbits just 57.9 million km from the Sun, so its year lasts only 88 days.";
                case "venus": return "Venus is 2nd from the Sun, 108.2 million km away, and it is the hottest planet.";
                case "earth": return "Earth is 3rd from the Sun, 149.6 million km away. Sunlight takes about 8 minutes to reach us.";
                case "mars": return "Mars is 4th from the Sun, 227.9 million km away, so a year there lasts 687 days.";
                case "jupiter": return "Jupiter is 5th from the Sun, 778.5 million km away, past the asteroid belt.";
                case "saturn": return "Saturn is 6th from the Sun, about 1.43 billion km away.";
                case "uranus": return "Uranus is 7th from the Sun, about 2.87 billion km away. One year there is 84 Earth years.";
                case "neptune": return "Neptune is about 4.5 billion km from the Sun. Sunlight takes over 4 hours to get there.";
                default: return "";
            }
        }

        public static string OrdinalWord(int n)
        {
            switch (n)
            {
                case 1: return "1st";
                case 2: return "2nd";
                case 3: return "3rd";
                default: return n + "th";
            }
        }
    }

    /// 一局谜题的状态：缺太阳卡 → 出题 → 对 / 错（可再试一次）/ 揭晓 → 下一题 → 结算。
    public sealed class SunQuizGame
    {
        private SunQuizQuestion[] questions = new SunQuizQuestion[0];
        private bool sunPresent;

        public SunQuizPhase Phase { get; private set; } = SunQuizPhase.Finished;
        public int Index { get; private set; }
        public int Score { get; private set; }
        public int Attempts { get; private set; }
        public int Count => questions.Length;
        public SunQuizVerdict LastVerdict { get; private set; }
        public string LastGuessId { get; private set; }
        public SunQuizQuestion Current => questions[Math.Min(Index, questions.Length - 1)];

        public void Start(SunQuizQuestion[] newQuestions, bool sunOnTable)
        {
            questions = newQuestions ?? new SunQuizQuestion[0];
            Index = Score = 0;
            sunPresent = sunOnTable;
            BeginQuestion();
        }

        /// 只有「等太阳卡」和「出题中」会因太阳卡进出而切换；反馈画面不打断。
        public void SetSun(bool present)
        {
            sunPresent = present;
            if (Phase == SunQuizPhase.Asking && !present) Phase = SunQuizPhase.NeedSun;
            else if (Phase == SunQuizPhase.NeedSun && present) Phase = SunQuizPhase.Asking;
        }

        /// 访客放上一张行星卡作答。出题中、或刚答错还在看提示时都可以接着作答。
        public SunQuizVerdict Answer(string planetId)
        {
            if (Phase != SunQuizPhase.Asking && Phase != SunQuizPhase.Wrong) return SunQuizVerdict.NotAPlanet;
            var verdict = SunQuiz.Judge(Current, planetId);
            if (verdict == SunQuizVerdict.NotAPlanet) return verdict;
            LastVerdict = verdict;
            LastGuessId = planetId;
            if (verdict == SunQuizVerdict.Correct)
            {
                Score++;
                Phase = SunQuizPhase.Correct;
                return verdict;
            }
            Attempts++;
            Phase = Attempts >= SunQuiz.AttemptsPerQuestion ? SunQuizPhase.Revealed : SunQuizPhase.Wrong;
            return verdict;
        }

        /// 答错提示看完后回到出题状态。
        public void Retry()
        {
            if (Phase == SunQuizPhase.Wrong) Phase = sunPresent ? SunQuizPhase.Asking : SunQuizPhase.NeedSun;
        }

        public void Next()
        {
            if (Phase != SunQuizPhase.Correct && Phase != SunQuizPhase.Revealed) return;
            Index++;
            BeginQuestion();
        }

        private void BeginQuestion()
        {
            Attempts = 0;
            LastGuessId = null;
            if (Index >= questions.Length) Phase = SunQuizPhase.Finished;
            else Phase = sunPresent ? SunQuizPhase.Asking : SunQuizPhase.NeedSun;
        }
    }
}
