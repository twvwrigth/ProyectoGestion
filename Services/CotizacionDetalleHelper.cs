using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Proyecto.Services;

public static class CotizacionDetalleHelper
{
    public static string Formatear(string? detalle, bool? bonificacionExamen)
    {
        if (string.IsNullOrWhiteSpace(detalle))
            return string.Empty;

        string texto = detalle.Trim();
        if (!texto.StartsWith("{", StringComparison.Ordinal))
            return texto;

        try
        {
            using var doc = JsonDocument.Parse(texto);
            var root = doc.RootElement;
            var productos = new List<string>();
            var micas = new List<string>();

            if (root.TryGetProperty("Lineas", out var lineas) && lineas.ValueKind == JsonValueKind.Array)
            {
                foreach (var lin in lineas.EnumerateArray())
                {
                    string tipo = lin.TryGetProperty("Tipo", out var t) && t.ValueKind == JsonValueKind.String
                        ? t.GetString() ?? string.Empty : string.Empty;
                    string desc = lin.TryGetProperty("Descripcion", out var d) && d.ValueKind == JsonValueKind.String
                        ? d.GetString() ?? string.Empty : string.Empty;
                    decimal precio = lin.TryGetProperty("Precio", out var p) && p.ValueKind == JsonValueKind.Number
                        ? p.GetDecimal() : 0m;
                    if (string.IsNullOrWhiteSpace(desc))
                        continue;

                    string parte = precio > 0m ? $"{desc} (${precio:0.00})" : desc;
                    if (tipo == "producto")
                        productos.Add(parte);
                    else if (tipo == "mica")
                        micas.Add(parte);
                    else
                        productos.Add(parte);
                }
            }

            var partes = new List<string>();
            partes.AddRange(productos);
            partes.AddRange(micas);

            if (productos.Count == 0)
            {
                string armazon = root.TryGetProperty("ArmazonDescripcion", out var a) && a.ValueKind == JsonValueKind.String
                    ? a.GetString() ?? string.Empty : string.Empty;
                partes.Add(string.IsNullOrWhiteSpace(armazon) ? "Armazón propio del cliente" : armazon);
            }
            if (micas.Count == 0)
            {
                string mica = root.TryGetProperty("MicaDescripcion", out var m) && m.ValueKind == JsonValueKind.String
                    ? m.GetString() ?? string.Empty : string.Empty;
                partes.Add(string.IsNullOrWhiteSpace(mica) ? "Mica propia del cliente" : mica);
            }

            if (partes.Count == 0)
                return texto;

            string resultado = string.Join(" + ", partes);
            if (bonificacionExamen == true)
                resultado += " - Bonificación examen";
            return resultado;
        }
        catch
        {
            return texto;
        }
    }
}
