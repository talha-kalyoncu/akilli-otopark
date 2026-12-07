FROM mcr.microsoft.com/dotnet/sdk:10.0
WORKDIR /src
COPY Deney.csproj Program.cs ./
RUN dotnet publish Deney.csproj -c Release -o /deney
WORKDIR /sonuclar
ENTRYPOINT ["dotnet", "/deney/Deney.dll", "/ayar/appsettings.json"]
