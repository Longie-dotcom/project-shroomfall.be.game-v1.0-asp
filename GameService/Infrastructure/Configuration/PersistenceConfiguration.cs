using Contract.Enum.MetaDomain.Effect;
using Contract.Enum.MetaDomain.Item;
using Domain.Abstraction;
using Domain.DomainException;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using ResponseCode;

namespace Infrastructure.Configuration
{
    public static class PersistenceConfiguration
    {
        #region Attributes
        #endregion

        #region Properties
        #endregion

        #region Methods
        public static IServiceCollection AddPersistenceConfiguration(
            this IServiceCollection services)
        {
            RegisterMongoTypes();

            var mongoConnection = Environment.GetEnvironmentVariable("MONGO_CONNECTION_STRING");
            if (string.IsNullOrWhiteSpace(mongoConnection))
                throw new InternalException(
                    InfrastructureCode.PersistenceConfigurationCode.MongoConnectionStringMissing,
                    "Critical infrastructure configuration missing. Environment variable 'MONGO_CONNECTION_STRING' was not found.");

            var mongoDbName = Environment.GetEnvironmentVariable("MONGO_DATABASE_NAME");
            if (string.IsNullOrWhiteSpace(mongoDbName))
                throw new InternalException(
                    InfrastructureCode.PersistenceConfigurationCode.MongoDatabaseNameMissing,
                    "Critical infrastructure configuration missing. Environment variable 'MONGO_DATABASE_NAME' was not found.");

            services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnection));
            services.AddScoped<GameDBContext>(sp =>
            {
                var client = sp.GetRequiredService<IMongoClient>();
                var database = client.GetDatabase(mongoDbName);

                return new GameDBContext(database);
            });

            return services;
        }

        public static void RegisterMongoTypes()
        {
            // MONGODB
            BsonSerializer.RegisterSerializer(new EnumSerializer<EquipmentSlot>(BsonType.String));
            BsonSerializer.RegisterSerializer(new EnumSerializer<AttributeType>(BsonType.String));

            var snapshotTypes = typeof(ComponentSnapshot).Assembly
                .GetTypes()
                .Where(t => t != typeof(ComponentSnapshot) && !t.IsAbstract && typeof(ComponentSnapshot).IsAssignableFrom(t))
                .ToList();

            if (!BsonClassMap.IsClassMapRegistered(typeof(ComponentSnapshot)))
            {
                BsonClassMap.RegisterClassMap<ComponentSnapshot>(cm =>
                {
                    cm.AutoMap();
                    cm.SetIsRootClass(true);

                    foreach (var snapshotType in snapshotTypes)
                    {
                        cm.AddKnownType(snapshotType);
                    }
                });
            }
        }
        #endregion
    }
}