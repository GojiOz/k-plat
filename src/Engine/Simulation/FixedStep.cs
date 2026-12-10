namespace KPlat.Engine;

public sealed class FixedStep {
  public const double Seconds = 1.0 / 60;
  private double remainder;

  public int Advance(double elapsed, Action tick) {
    remainder += Math.Clamp(elapsed, 0, 0.25);
    int count = 0;
    while (remainder + 1e-10 >= Seconds) {
      remainder -= Seconds;
      tick();
      count++;
    }
    return count;
  }

  public void Reset() => remainder = 0;
}
