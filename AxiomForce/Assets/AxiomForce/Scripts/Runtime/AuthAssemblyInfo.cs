using System.Runtime.CompilerServices;

// The test assemblies reach internal seams such as LocalPlayerSaves.
[assembly: InternalsVisibleTo("AxiomForce.Tests.EditMode")]
[assembly: InternalsVisibleTo("AxiomForce.Tests.PlayMode")]
// The optional Epic assembly registers its sign-in with EpicConnection.
[assembly: InternalsVisibleTo("AxiomForce.Eos")]
