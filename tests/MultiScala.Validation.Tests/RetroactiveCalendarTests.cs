using MultiScala.Scheduling;
using Xunit;

namespace MultiScala.Validation.Tests;

public class RetroactiveCalendarTests
{
    private static readonly DateOnly Ref = new(2026, 11, 29);

    [Theory]
    [InlineData(2026, 11, 29, 2026, 12, 5)]   // delta 0: o próprio dia de referência (sábado)
    [InlineData(2026, 12, 6, 2026, 12, 11)]   // delta 1: sexta
    [InlineData(2026, 12, 13, 2026, 12, 17)]  // delta 2: quinta
    [InlineData(2026, 12, 20, 2026, 12, 23)]  // delta 3: quarta
    [InlineData(2026, 12, 27, 2026, 12, 29)]  // delta 4: terça
    [InlineData(2027, 1, 3, 2027, 1, 4)]      // delta 5: segunda (virada de ano)
    [InlineData(2027, 1, 10, 2027, 1, 16)]    // delta 6: recomeça no sábado
    public void ReferenciaSabado_DeltasPositivos(int wy, int wm, int wd, int ry, int rm, int rd)
        => Assert.Equal(new DateOnly(ry, rm, rd), RetroactiveCalendar.RetroDate(new DateOnly(wy, wm, wd), Ref, DayOfWeek.Saturday));

    [Theory]
    [InlineData(2026, 11, 22, 2026, 11, 23)]  // delta -1: índice (0-1) mod 6 = 5, segunda
    [InlineData(2026, 11, 15, 2026, 11, 17)]  // delta -2: terça
    [InlineData(2026, 11, 8, 2026, 11, 11)]   // delta -3: quarta
    [InlineData(2026, 10, 18, 2026, 10, 24)]  // delta -6: volta ao sábado
    [InlineData(2026, 10, 11, 2026, 10, 12)]  // delta -7: segunda
    public void ReferenciaSabado_DeltasNegativos(int wy, int wm, int wd, int ry, int rm, int rd)
        => Assert.Equal(new DateOnly(ry, rm, rd), RetroactiveCalendar.RetroDate(new DateOnly(wy, wm, wd), Ref, DayOfWeek.Saturday));

    [Fact]
    public void ReferenciaSegunda_AvancaParaSabado() // posição 5, delta 1 -> índice 0
        => Assert.Equal(new DateOnly(2026, 12, 12), RetroactiveCalendar.RetroDate(new DateOnly(2026, 12, 6), Ref, DayOfWeek.Monday));

    [Fact]
    public void ReferenciaQuinta_DeltaNegativoTres_VaiParaSegunda() // posição 2, delta -3 -> índice -1 -> 5 (segunda)
        => Assert.Equal(new DateOnly(2026, 11, 9), RetroactiveCalendar.RetroDate(new DateOnly(2026, 11, 8), Ref, DayOfWeek.Thursday));

    [Fact]
    public void ReferenciaDomingo_ELancaExcecao()
    {
        Assert.False(RetroactiveCalendar.IsValidReference(Ref, DayOfWeek.Sunday));
        Assert.Throws<ArgumentException>(() => RetroactiveCalendar.RetroDate(Ref, Ref, DayOfWeek.Sunday));
    }
}
