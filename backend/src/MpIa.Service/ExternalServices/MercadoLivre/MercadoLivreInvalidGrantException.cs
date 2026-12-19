using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MpIa.Domain;

using MpIa.Domain.Interfaces;

namespace MpIa.Service.ExternalServices.MercadoLivre;

public sealed class MercadoLivreInvalidGrantException()
    : Exception("invalid_grant");
