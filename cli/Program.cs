// A redirected Windows console would otherwise use its own code page and break the JSON output.
Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
return Trysac.UnityAssetIntake.Cli.Run(args, Console.Out, Console.Error);
