using System;
using Vj_S0le_0.Audio;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do ganho de entrada reativa. Congela o comportamento que faz a
/// guitarra fraca do Studio 24c chegar aos pisos dos shaders sem amplificar
/// silêncio e sem clipping.
/// </summary>
public class AudioInputGainTests
{
    [Fact]
    public void Quiet_Guitar_Is_Lifted_Into_Visible_Range()
    {
        // Sonda real de 2026-12-20: CH0 rms=0,000083, pico=0,000385.
        var gain = AudioInputGain.DesiredGain(0.000083f, 0.000385f, 1e-5f, 3.0);

        Assert.InRange(gain, 2000f, AudioInputGain.MaxGain);
        Assert.True(0.000083f * gain >= 0.15f, "o sinal amplificado deve passar do piso dos shaders");
    }

    [Fact]
    public void Silence_Is_Not_Amplified()
    {
        Assert.Equal(1f, AudioInputGain.DesiredGain(1e-5f, 1e-5f, 1e-5f, 3.0));
        Assert.Equal(1f, AudioInputGain.DesiredGain(0f, 0f, 1e-5f, 10.0));

        // Rumor pouco acima do piso não vira energia visual, mesmo depois
        // que o piso caiu em um bloco silencioso.
        Assert.Equal(1f, AudioInputGain.DesiredGain(1.4e-5f, 2e-5f, 1e-5f, 3.0));
        Assert.Equal(1f, AudioInputGain.DesiredGain(1.4e-5f, 2e-5f, 1e-6f, 3.0));
    }

    [Fact]
    public void Peak_Guard_Prevents_Clipping()
    {
        // Com gain=3 o alvo seria 0,54/0,1=5,4, mas o pico 0,8 limita a 0,95/0,8.
        var gain = AudioInputGain.DesiredGain(0.1f, 0.8f, 1e-5f, 3.0);
        Assert.InRange(gain, 1.18f, 1.20f);
        Assert.True(0.8f * gain <= 0.95f);
    }

    [Fact]
    public void User_Gain_Raises_The_Target_Level()
    {
        var at1 = AudioInputGain.DesiredGain(0.1f, 0.2f, 1e-5f, 1.0);
        var at3 = AudioInputGain.DesiredGain(0.1f, 0.2f, 1e-5f, 3.0);

        Assert.Equal(1.8f, at1, 2);
        // O pico 0,2 limita o ganho a 0,95/0,2=4,75 antes do clamp de 5,4.
        Assert.Equal(4.75f, at3, 2);
        Assert.True(at3 > at1);
    }

    [Fact]
    public void Noise_Floor_Drops_Instantly_And_Never_Rises()
    {
        Assert.Equal(1e-6f, AudioInputGain.NextNoiseFloor(1e-5f, 1e-6f));
        Assert.Equal(1e-6f, AudioInputGain.NextNoiseFloor(1e-6f, 0.01f));

        // 10 s de nota sustentada (~86 blocos/s) não podem elevar o piso e
        // reduzir a sensibilidade — era exatamente a falha relatada.
        var floor = 1e-5f;
        for (var i = 0; i < 860; i++)
            floor = AudioInputGain.NextNoiseFloor(floor, 0.393f);
        Assert.Equal(1e-5f, floor);
    }

    [Fact]
    public void Loud_Input_Is_Unaffected_By_Low_Noise_Floor()
    {
        var withLowFloor = AudioInputGain.DesiredGain(0.3f, 0.4f, 1e-7f, 1.0);
        var withTypicalFloor = AudioInputGain.DesiredGain(0.3f, 0.4f, 1e-5f, 1.0);

        Assert.Equal(withTypicalFloor, withLowFloor, 2);
        Assert.Equal(0.6f, withLowFloor, 2);
    }
}
