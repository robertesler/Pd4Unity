

public struct SoundEffects
{
    sRain rain;
    sWind wind;

    public struct parameters
    {
        public float rainIntensity;
        public float windIntensity;
        public float rainGain;
        public float windGain;
    }

    public parameters _params;

     /********************** 
     //used for compile time checks to ensure that the struct is unmanaged.  
    static void RequiresUnmanaged<T>()
    where T : unmanaged
    {
    }
    ************************/
    public void Create()
    {
        rain.Create();
        wind.Create();
    }

    public void Dispose()
    {
        rain.Dispose();
        wind.Dispose();
    }

    public void setParameters(parameters p)
    {
        _params = p;
        rain.RainIntensity = _params.rainIntensity;
        rain.setIntensity(_params.rainIntensity);
        rain.RainVolume = _params.rainGain;
        wind.WindFrequency = _params.windIntensity;
        wind.Gain = _params.windGain;
    }

    public double[] perform()
    {
        double[] output = new double[2];
        double rainOut = rain.perform() * _params.rainGain;
        double[] windOut = wind.perform();

        output[0] = rainOut + windOut[0];
        output[1] = rainOut + windOut[1];

        return output;
    }
}
