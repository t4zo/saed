using SAED.Core.Entities;
using System;
using Xunit;

namespace SAED.UnitTests
{
    public class CpfTests
    {
        [Theory]
        [InlineData("529.982.247-25")]
        [InlineData("52998224725")]
        [InlineData(" 192.371.400-70 ")]
        [InlineData("661.354.740-90")]
        public void IsValid_aceita_cpf_valido_com_ou_sem_pontuacao(string codigo)
        {
            Assert.True(Cpf.IsValid(codigo));
            Assert.True(new Cpf(codigo).IsValid());
        }

        [Theory]
        [InlineData("529.982.247-26")] // segundo dígito errado
        [InlineData("529.982.247-15")] // primeiro dígito errado
        [InlineData("111.111.111-11")] // todos iguais
        [InlineData("000.000.000-00")]
        [InlineData("5299822472")]     // 10 dígitos
        [InlineData("529982247255")]   // 12 dígitos
        [InlineData("abc.def.ghi-jk")] // antes lançava FormatException
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public void IsValid_rejeita_cpf_invalido(string? codigo)
        {
            Assert.False(Cpf.IsValid(codigo));
        }

        [Fact]
        public void Conversao_implicita_lanca_para_cpf_invalido()
        {
            Assert.Throws<ArgumentException>(() =>
            {
                Cpf cpf = "123.456.789-00";
            });
        }

        [Fact]
        public void Conversao_implicita_mantem_o_codigo_informado()
        {
            Cpf cpf = "529.982.247-25";

            Assert.Equal("529.982.247-25", cpf.Codigo);
            Assert.Equal("52998224725", cpf.Normalize());
        }

        [Theory]
        [InlineData("529.982.247-25", "***.982.247-**")]
        [InlineData("52998224725", "***.982.247-**")]
        [InlineData("123", "***")]
        [InlineData(null, "***")]
        public void Masked_mostra_so_os_digitos_do_meio(string? codigo, string esperado)
        {
            Assert.Equal(esperado, new Cpf(codigo).Masked());
        }
    }
}
