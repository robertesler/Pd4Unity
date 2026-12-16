
public struct sWind
{
    public double WindFrequency;
    public double Gain;
    private sWindGen windGen;

    public void Create()
    {
        WindFrequency = 0.25F;
        Gain = 1.0F;
        windGen.Create();
    }

   
    public void Dispose()
    {
        windGen.Dispose();
    }

    //All DSP code goes here
    public double[] perform()
    {

        windGen.setWindFreq(WindFrequency);
        double[] windOut = new double[2];
        windOut = windGen.perform();
        double[] output = new double[2];
        output[0] = windOut[0] * Gain;
        output[1] = windOut[1] * Gain;
        return output;
    }
}
