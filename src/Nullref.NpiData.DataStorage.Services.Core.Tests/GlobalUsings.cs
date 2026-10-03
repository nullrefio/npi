global using Microsoft.EntityFrameworkCore;
global using Microsoft.Extensions.Logging.Abstractions;
global using NodaTime;
global using Nullref.Common.Caching;
global using Nullref.Common.ModelBases;
global using Nullref.Common.ModelBases.Exceptions;
global using Nullref.Common.ModelBases.Models;
global using Nullref.EFCore.Extensions;
global using Nullref.NpiData.DataStorage.Services.Core;
global using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Models;
global using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Services;
global using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
global using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
global using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;
global using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
global using Nullref.NpiData.Domain.Types;
global using Nullref.NpiData.Infrastructure;
global using Nullref.NpiData.MockData;
global using Xunit;
global using Xunit.Abstractions;
global using DbEntity = Nullref.NpiData.DataStorage.Entity;

[assembly: System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
