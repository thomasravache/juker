using Juker.TestKit.E2E;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

// Um AppHost por execução, desligado no fim (SPEC-0031).
[assembly: AssemblyFixture(typeof(AppHostShutdown))]

// Nenhuma classe roda ao mesmo tempo que outra: o relógio do servidor é um só para todas (SPEC-0031).
[assembly: Parallelization(Mode = ParallelMode.None)]
