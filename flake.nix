{
  inputs = {
    nixpkgs.url = "nixpkgs/nixos-26.11";
  };
  outputs = inputs @ {
    self,
    nixpkgs,
    ...
  }: let
    system = "x86_64-linux";
    pkgs = import nixpkgs {
      inherit system;
    };

    # rysy needs both dotnet sdk 8 (for Celeste) and dotnet sdk 10 for the actual app
    # https://github.com/NixOS/nixpkgs/blob/master/doc/languages-frameworks/dotnet.section.md#dependencies-on-sdk-packages-dependencies-on-sdk-packages
    dotnet-sdk = 
      with pkgs.dotnetCorePackages;
      sdk_10_0
      // {
        inherit
          (combinePackages [
            sdk_10_0
            sdk_8_0
          ])
          packages
          targetPackages
          ;
      };

    runtimeDeps = with pkgs; [
      libGL
      # x11
      libx11
      libxext
      # wayland
      wayland
      libxkbcommon
      # nfd deps
      gtk3
      glib
    ];
  in {
    packages."${system}" = rec {
      default = rysy;
      rysy = let
        csproj = builtins.readFile ./Rysy/Rysy.csproj;
        versionMatch = builtins.match ".*<Version>([^<]+)</Version>.*" csproj;
        version = if versionMatch != null then builtins.head versionMatch else "0.0.0";
      in pkgs.buildDotnetModule.override ({
        # prevent SDK packages warning
        addNuGetDeps = pkgs.dotnetCorePackages.addNuGetDeps.override {
          fetchNupkg = pkgs.dotnetCorePackages.fetchNupkg.override { allowSdkPackages = true; };
        };
      }) rec {
        pname = "rysy";
        inherit version;

        src = ./.;
        executables = [ "Rysy" ];
        projectFile = "Rysy/Rysy.csproj";
        nugetDeps = ./nix/deps.json;

        inherit runtimeDeps;
        
        # wrapGAppsHook necessary for nfd to work
        nativeBuildInputs = with pkgs; [ wrapGAppsHook3 ];

        inherit dotnet-sdk;
        dotnet-runtime = pkgs.dotnetCorePackages.runtime_10_0;

        meta = {
          mainProgram = "Rysy";
        };
      };
    };
    
    devShells."${system}".default = pkgs.mkShell {
      LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath runtimeDeps;
      packages = [ dotnet-sdk ];
      
      # necessary for nfd to work inside the shell
      nativeBuildInputs = with pkgs; [ wrapGAppsHook3 ];
      shellHook = ''
        export XDG_DATA_DIRS="$GSETTINGS_SCHEMAS_PATH:$XDG_DATA_DIRS"
      '';
    };
  };
}
