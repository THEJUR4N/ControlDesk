internal sealed class Movement
{
	private double last = -1.0;

	private bool armed;

	public void Reset()
	{
		last = -1.0;
		armed = false;
	}

	public double Check(double now, bool changed, bool test, bool healthy)
	{
		if (!test || !healthy)
		{
			Reset();
			return 0.0;
		}
		if (!changed)
		{
			return 0.0;
		}
		double num = ((last < 0.0) ? 0.0 : (now - last));
		double result = ((armed && num >= 80.0) ? num : 0.0);
		armed = num > 0.0 && num < 80.0;
		last = now;
		return result;
	}
}
