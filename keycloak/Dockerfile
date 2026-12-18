FROM maven:3.9-eclipse-temurin-21 AS build
WORKDIR /src
COPY turnstile-provider/ ./
RUN mvn -q -DskipTests package

FROM quay.io/keycloak/keycloak:26.0
COPY --from=build /src/target/farolml-turnstile-provider-1.0.0.jar /opt/keycloak/providers/
RUN /opt/keycloak/bin/kc.sh build
