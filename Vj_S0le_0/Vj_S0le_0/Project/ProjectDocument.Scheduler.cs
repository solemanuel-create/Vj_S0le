using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vj_S0le_0.Project;

/// <summary>
/// Agendador de cenas para instalacoes (Fase 15): itens disparam por
/// relogio de parede (nao por frame — licao do vj-show: schedule por
/// show-time). Persistido no projeto; editavel via JSON/args.
/// </summary>
public sealed class SchedulerSettings
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("items")]
    public List<SchedulerItem> Items { get; set; } = new();
}

public sealed class SchedulerItem
{
    /// <summary>Horario local "HH:mm" (24h).</summary>
    [JsonPropertyName("time")]
    public string Time { get; set; } = "08:00";

    /// <summary>Bitmask de dias: seg=1, ter=2, qua=4, qui=8, sex=16,
    /// sab=32, dom=64. 127 = todos os dias.</summary>
    [JsonPropertyName("days")]
    public int Days { get; set; } = 127;

    /// <summary>"scene" (vai p/ Scene), "next", "prev", "play", "pause",
    /// "stop" (transporte do cinema).</summary>
    [JsonPropertyName("action")]
    public string Action { get; set; } = "scene";

    /// <summary>Indice da cena alvo (action="scene"); -1 = proxima/atual+1
    /// tratado pelo action.</summary>
    [JsonPropertyName("scene")]
    public int Scene { get; set; } = -1;

    /// <summary>Rotulo livre p/ operador (aparece no log/UI).</summary>
    [JsonPropertyName("label")]
    public string Label { get; set; } = "";
}

