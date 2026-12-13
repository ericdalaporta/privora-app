using System;
using System.Collections.Generic;
using System.Linq;
using Privora.Core;

namespace Privora.Tests
{
    /// <summary>Etapa 5: guided removal checklist for intimate-image cases. Synthetic cases only.</summary>
    public static class ChecklistTests
    {
        private static Incident Intimate(string platform)
        {
            return new Incident { Title = "Caso sintético", Type = IncidentType.IntimateImageNonConsensual, Platform = platform };
        }

        [Test]
        public static void OnlyIntimateCasesGetTheChecklistInOrder()
        {
            Assert.Equal(0, RemovalChecklist.For(new Incident { Type = IncidentType.ImpersonationProfile }).Count, "outros tipos: sem checklist");
            var ids = RemovalChecklist.For(Intimate("Rede fictícia")).Select(s => s.Id).ToList();
            Assert.True(ids.SequenceEqual(new[] { "google-ncei", "stopncii", "plataforma", "art21", "safernet-denuncie" }), "passos na ordem: " + string.Join(",", ids));
        }

        [Test]
        public static void LinksAreOnlyVerifiedHttpsCatalogAddresses()
        {
            foreach (var s in RemovalChecklist.For(Intimate("")))
            {
                if (s.Url == null) continue;
                var e = ResourceCatalog.Entries.Single(x => x.Id == s.Id);
                Assert.True(s.Url.StartsWith("https://") && s.Url == e.Url && !string.IsNullOrEmpty(e.VerifiedOn), "endereço verificado do catálogo: " + s.Id);
            }
            var withUrl = RemovalChecklist.For(Intimate("")).Where(s => s.Url != null).Select(s => s.Id).ToList();
            Assert.True(withUrl.SequenceEqual(new[] { "google-ncei", "stopncii", "safernet-denuncie" }), "só os canais do catálogo têm endereço: " + string.Join(",", withUrl));
        }

        [Test]
        public static void UnverifiedOrPlainHttpEntriesLoseTheirLink()
        {
            Func<string, ResourceEntry> lookup = id =>
            {
                var e = ResourceCatalog.Entries.Single(x => x.Id == id);
                if (id == "stopncii") return new ResourceEntry { Id = e.Id, Name = e.Name, Url = e.Url, VerifiedOn = null, Description = e.Description };
                if (id == "google-ncei") return new ResourceEntry { Id = e.Id, Name = e.Name, Url = "http://exemplo.invalid/form", VerifiedOn = "2026-12-12", Description = e.Description };
                return e;
            };
            var steps = RemovalChecklist.Build(IncidentType.IntimateImageNonConsensual, "", lookup);
            foreach (var id in new[] { "stopncii", "google-ncei" })
            {
                var s = steps.Single(x => x.Id == id);
                Assert.True(s.Url == null, "sem link: " + id);
                Assert.True(s.LinkNote.Contains("a verificar"), "marcado a verificar: " + id);
            }
            Assert.True(steps.Single(x => x.Id == "safernet-denuncie").Url != null, "verificado continua com link");
        }

        [Test]
        public static void PlatformStepUsesTheCasePlatformAndHasNoInventedLink()
        {
            var s = RemovalChecklist.For(Intimate("Rede fictícia")).Single(x => x.Id == "plataforma");
            Assert.True(s.Title.Contains("Rede fictícia") && s.Channel == "Denúncia na plataforma: Rede fictícia", "usa a plataforma do caso");
            Assert.True(s.Url == null && s.LinkNote.Contains("a verificar"), "sem endereço inventado");
            var blank = RemovalChecklist.For(Intimate("  ")).Single(x => x.Id == "plataforma");
            Assert.Equal("Denúncia na plataforma", blank.Channel, "sem plataforma informada");
        }

        [Test]
        public static void Art21StepPointsToTheTemplate()
        {
            var s = RemovalChecklist.For(Intimate("")).Single(x => x.Id == "art21");
            Assert.Equal(NoticeTemplates.Art21, s.TemplateId, "modelo do art. 21");
            Assert.True(s.Url == null, "sem link externo");
        }

        [Test]
        public static void EachStepBecomesADraftRequestAndCountsAsDone()
        {
            var inc = Intimate("Rede fictícia");
            var steps = RemovalChecklist.For(inc);
            Assert.Equal(0, RemovalChecklist.DoneCount(inc), "nada registrado");
            var r = RemovalChecklist.NewRequest(steps[0]);
            Assert.True(r.Channel == steps[0].Channel && r.Status == RequestStatus.Draft && r.SubmittedOn == null, "rascunho com o canal do passo");
            Assert.True(r.Notes.Contains("checklist"), "origem anotada");
            inc.Requests.Add(r);
            Assert.True(RemovalChecklist.IsDone(inc, steps[0]) && !RemovalChecklist.IsDone(inc, steps[1]), "só o passo registrado");
            Assert.Equal(1, RemovalChecklist.DoneCount(inc), "1 de 5");
            inc.Requests.Add(new RemovalRequest { Channel = "  " + steps[1].Channel.ToUpperInvariant() + " " });
            Assert.True(RemovalChecklist.IsDone(inc, steps[1]), "pedido digitado à mão com o mesmo canal também conta");
        }

        [Test]
        public static void LegalProvisionsAreOnlyCitedAsToBeConfirmed()
        {
            string note = RemovalChecklist.LegalNote;
            Assert.True(note.Contains("218-C") && note.Contains("LGPD") && note.Contains("a confirmar por advogado(a)"), "citação condicionada: " + note);
            foreach (var s in RemovalChecklist.For(Intimate("")))
            {
                string all = s.Title + " " + s.What + " " + s.LinkNote;
                if (all.Contains("218-C") || all.Contains("LGPD")) Assert.True(all.Contains("a confirmar por advogado(a)"), "passo " + s.Id + " cita lei sem condição");
                Assert.False(all.Contains("garant") || all.Contains("será removid"), "passo " + s.Id + " promete remoção");
            }
        }
    }
}
