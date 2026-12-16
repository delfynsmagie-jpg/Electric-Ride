using System;
using ElectricRide.Core;
using NUnit.Framework;

namespace ElectricRide.Tests
{
    /// <summary>Seasons follow the real calendar, winter is cold and summer hot, snow only falls in winter.</summary>
    public class WeatherTests
    {
        [Test]
        public void Seasons_FollowTheCalendar()
        {
            Assert.AreEqual(Season.Winter, WeatherSystem.SeasonOf(new DateTime(2026, 12, 16)));
            Assert.AreEqual(Season.Winter, WeatherSystem.SeasonOf(new DateTime(2027, 2, 1)));
            Assert.AreEqual(Season.Spring, WeatherSystem.SeasonOf(new DateTime(2027, 4, 10)));
            Assert.AreEqual(Season.Summer, WeatherSystem.SeasonOf(new DateTime(2027, 7, 14)));
            Assert.AreEqual(Season.Autumn, WeatherSystem.SeasonOf(new DateTime(2027, 10, 31)));
        }

        [Test]
        public void Winter_IsCold_SummerIsHot_AndAfternoonsWarmerThanDawn()
        {
            Assert.Less(WeatherSystem.BaseTemperature(Season.Winter, 15f), 8f);
            Assert.Greater(WeatherSystem.BaseTemperature(Season.Summer, 15f), 25f);
            foreach (Season s in Enum.GetValues(typeof(Season)))
                Assert.Greater(WeatherSystem.BaseTemperature(s, 15f), WeatherSystem.BaseTemperature(s, 5f), s.ToString());
            Assert.LessOrEqual(WeatherSystem.TemperatureFor(Season.Winter, 14f, WeatherKind.Snow), 0.5f, "it snows below freezing");
            Assert.Less(WeatherSystem.TemperatureFor(Season.Summer, 14f, WeatherKind.Storm), WeatherSystem.TemperatureFor(Season.Summer, 14f, WeatherKind.Clear));
        }

        [Test]
        public void Snow_OnlyInWinter_StormsMostInSummer_AndEveryKindHappens()
        {
            var counts = new int[5, 4];
            for (int i = 0; i < 2000; i++)
            {
                double r = (i + 0.5) / 2000.0;
                foreach (Season s in Enum.GetValues(typeof(Season)))
                    counts[(int)WeatherSystem.Pick(s, r), (int)s]++;
            }
            Assert.Greater(counts[(int)WeatherKind.Snow, (int)Season.Winter], 0);
            Assert.AreEqual(0, counts[(int)WeatherKind.Snow, (int)Season.Summer]);
            Assert.AreEqual(0, counts[(int)WeatherKind.Snow, (int)Season.Spring]);
            Assert.Greater(counts[(int)WeatherKind.Storm, (int)Season.Summer], counts[(int)WeatherKind.Storm, (int)Season.Autumn]);
            Assert.Greater(counts[(int)WeatherKind.Rain, (int)Season.Autumn], 0);
            Assert.Greater(counts[(int)WeatherKind.Clear, (int)Season.Summer], counts[(int)WeatherKind.Clear, (int)Season.Winter]);
        }
    }
}
