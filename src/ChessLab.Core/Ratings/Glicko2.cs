namespace ChessLab.Core.Ratings;

public readonly record struct Glicko2Rating(double Rating, double Deviation, double Volatility)
{
    public const double DefaultRating = 1500;
    public const double DefaultDeviation = 350;
    public const double DefaultVolatility = 0.06;
    public const double ProvisionalDeviation = 110;
    public const double MinimumDeviation = 45;

    public static Glicko2Rating Initial { get; } = new(DefaultRating, DefaultDeviation, DefaultVolatility);

    public bool IsProvisional => Deviation > ProvisionalDeviation;
}

public readonly record struct Glicko2Opponent(double Rating, double Deviation, double Score);

public static class Glicko2
{
    private const double Scale = 173.7178;
    private const double Tau = 0.75;
    private const double ConvergenceTolerance = 0.000001;

    public static Glicko2Rating AgeDeviation(Glicko2Rating rating, double idlePeriods)
    {
        if (idlePeriods <= 0)
            return rating;

        var phi = rating.Deviation / Scale;
        var aged = Math.Sqrt(phi * phi + idlePeriods * rating.Volatility * rating.Volatility) * Scale;
        return rating with { Deviation = Math.Min(aged, Glicko2Rating.DefaultDeviation) };
    }

    public static Glicko2Rating Update(Glicko2Rating player, IReadOnlyCollection<Glicko2Opponent> results)
    {
        if (results.Count == 0)
            return player;

        var mu = (player.Rating - Glicko2Rating.DefaultRating) / Scale;
        var phi = player.Deviation / Scale;

        var inverseVariance = 0.0;
        var scoreSum = 0.0;
        foreach (var opponent in results)
        {
            var opponentMu = (opponent.Rating - Glicko2Rating.DefaultRating) / Scale;
            var g = G(opponent.Deviation / Scale);
            var expected = Expected(mu, opponentMu, g);
            inverseVariance += g * g * expected * (1 - expected);
            scoreSum += g * (opponent.Score - expected);
        }

        var variance = 1 / inverseVariance;
        var delta = variance * scoreSum;
        var sigma = NewVolatility(phi, player.Volatility, variance, delta);

        var phiStar = Math.Sqrt(phi * phi + sigma * sigma);
        var newPhi = 1 / Math.Sqrt(1 / (phiStar * phiStar) + 1 / variance);
        var newMu = mu + newPhi * newPhi * scoreSum;

        var deviation = Math.Clamp(newPhi * Scale, Glicko2Rating.MinimumDeviation, Glicko2Rating.DefaultDeviation);
        return new Glicko2Rating(newMu * Scale + Glicko2Rating.DefaultRating, deviation, sigma);
    }

    private static double G(double phi) => 1 / Math.Sqrt(1 + 3 * phi * phi / (Math.PI * Math.PI));

    private static double Expected(double mu, double opponentMu, double g) => 1 / (1 + Math.Exp(-g * (mu - opponentMu)));

    private static double NewVolatility(double phi, double sigma, double variance, double delta)
    {
        var a = Math.Log(sigma * sigma);
        double F(double x)
        {
            var ex = Math.Exp(x);
            var denominator = phi * phi + variance + ex;
            return ex * (delta * delta - phi * phi - variance - ex) / (2 * denominator * denominator) - (x - a) / (Tau * Tau);
        }

        var lower = a;
        double upper;
        if (delta * delta > phi * phi + variance)
        {
            upper = Math.Log(delta * delta - phi * phi - variance);
        }
        else
        {
            var k = 1;
            while (F(a - k * Tau) < 0)
                k++;
            upper = a - k * Tau;
        }

        var fLower = F(lower);
        var fUpper = F(upper);
        while (Math.Abs(upper - lower) > ConvergenceTolerance)
        {
            var candidate = lower + (lower - upper) * fLower / (fUpper - fLower);
            var fCandidate = F(candidate);
            if (fCandidate * fUpper <= 0)
            {
                lower = upper;
                fLower = fUpper;
            }
            else
            {
                fLower /= 2;
            }

            upper = candidate;
            fUpper = fCandidate;
        }

        return Math.Exp(lower / 2);
    }
}
