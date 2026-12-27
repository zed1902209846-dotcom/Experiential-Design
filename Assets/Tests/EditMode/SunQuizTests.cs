using NUnit.Framework;

namespace SolarSystemAR.Tests
{
    public class SunQuizTests
    {
        private static readonly SunQuizQuestion Closest = new SunQuizQuestion { kind = SunQuizKind.Closest, ordinal = 1 };
        private static readonly SunQuizQuestion Farthest = new SunQuizQuestion { kind = SunQuizKind.Farthest, ordinal = 8 };
        private static readonly SunQuizQuestion Third = new SunQuizQuestion { kind = SunQuizKind.Ordinal, ordinal = 3 };

        [Test]
        public void AnswersFollowDistanceOrder()
        {
            Assert.AreEqual("mercury", Closest.AnswerId);
            Assert.AreEqual("neptune", Farthest.AnswerId);
            Assert.AreEqual("earth", Third.AnswerId);
        }

        [Test]
        public void JudgeGivesDirectionHints()
        {
            Assert.AreEqual(SunQuizVerdict.Correct, SunQuiz.Judge(Third, "earth"));
            Assert.AreEqual(SunQuizVerdict.TooClose, SunQuiz.Judge(Third, "venus"));
            Assert.AreEqual(SunQuizVerdict.TooFar, SunQuiz.Judge(Third, "mars"));
            Assert.AreEqual(SunQuizVerdict.NotAPlanet, SunQuiz.Judge(Third, "sun"));
            Assert.AreEqual(SunQuizVerdict.NotAPlanet, SunQuiz.Judge(Third, "solarsystem"));
        }

        [Test]
        public void NewGameUsesThreeDistinctAnswersPlayableWithSunFaceUp()
        {
            var questions = SunQuiz.NewGame();
            Assert.AreEqual(3, questions.Length);
            Assert.AreEqual("mercury", questions[0].AnswerId);
            Assert.AreEqual("uranus", questions[1].AnswerId);
            Assert.AreEqual("saturn", questions[2].AnswerId);
            Assert.AreEqual("Which planet is 2nd FARTHEST from the Sun?", SunQuiz.Question(questions[1]));
            Assert.AreEqual("Which planet is 3rd FARTHEST from the Sun?", SunQuiz.Question(questions[2]));
            Assert.AreEqual(SunQuizVerdict.TooClose, SunQuiz.Judge(questions[1], "saturn"));
            Assert.AreEqual(SunQuizVerdict.TooFar, SunQuiz.Judge(questions[2], "uranus"));
        }

        [Test]
        public void WaitsForSunCardBeforeAsking()
        {
            var game = new SunQuizGame();
            game.Start(new[] { Closest }, false);
            Assert.AreEqual(SunQuizPhase.NeedSun, game.Phase);
            Assert.AreEqual(SunQuizVerdict.NotAPlanet, game.Answer("mercury"));
            game.SetSun(true);
            Assert.AreEqual(SunQuizPhase.Asking, game.Phase);
            game.SetSun(false);
            Assert.AreEqual(SunQuizPhase.NeedSun, game.Phase);
        }

        [Test]
        public void CorrectAnswerScoresAndAdvances()
        {
            var game = new SunQuizGame();
            game.Start(new[] { Closest, Farthest }, true);
            Assert.AreEqual(SunQuizVerdict.Correct, game.Answer("mercury"));
            Assert.AreEqual(SunQuizPhase.Correct, game.Phase);
            Assert.AreEqual(1, game.Score);
            game.Next();
            Assert.AreEqual(1, game.Index);
            Assert.AreEqual(SunQuizPhase.Asking, game.Phase);
        }

        [Test]
        public void SecondWrongAnswerRevealsWithoutScore()
        {
            var game = new SunQuizGame();
            game.Start(new[] { Third }, true);
            Assert.AreEqual(SunQuizVerdict.TooFar, game.Answer("jupiter"));
            Assert.AreEqual(SunQuizPhase.Wrong, game.Phase);
            game.Retry();
            Assert.AreEqual(SunQuizPhase.Asking, game.Phase);
            Assert.AreEqual(SunQuizVerdict.TooClose, game.Answer("mercury"));
            Assert.AreEqual(SunQuizPhase.Revealed, game.Phase);
            Assert.AreEqual(0, game.Score);
            game.Next();
            Assert.AreEqual(SunQuizPhase.Finished, game.Phase);
        }

        [Test]
        public void CanAnswerAgainWhileWrongHintIsShowing()
        {
            var game = new SunQuizGame();
            game.Start(new[] { Third }, true);
            game.Answer("mars");
            Assert.AreEqual(SunQuizVerdict.Correct, game.Answer("earth"));
            Assert.AreEqual(1, game.Score);
        }

        [Test]
        public void SunLeavingDuringFeedbackDoesNotInterrupt()
        {
            var game = new SunQuizGame();
            game.Start(new[] { Closest, Farthest }, true);
            game.Answer("mercury");
            game.SetSun(false);
            Assert.AreEqual(SunQuizPhase.Correct, game.Phase);
            game.Next();
            Assert.AreEqual(SunQuizPhase.NeedSun, game.Phase);
        }
    }
}
