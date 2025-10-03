using Microsoft.Extensions.DependencyInjection;

namespace Ugochukwu_TWS_CS.Tests.Console.DbTests
{
    

    public sealed class DummyScopeFactory : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => new DummyScope();

        private sealed class DummyScope : IServiceScope
        {
            public IServiceProvider ServiceProvider { get; } = new DummyProvider();
            public void Dispose() { }
        }

        private sealed class DummyProvider : IServiceProvider
        {
            public object? GetService(Type serviceType)
                => throw new InvalidOperationException($"Dummy provider cannot resolve {serviceType.FullName}. Use integration host if you want to flush.");
        }
    }

}
