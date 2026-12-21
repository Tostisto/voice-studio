A Piper voice, ready to run on another computer.

Try it
  pip install sherpa-onnx
  python speak.py "Your sentence." hello.wav

In your own app
  Load the .onnx model, tokens.txt and espeak-ng-data with sherpa-onnx
  (https://github.com/k2-fsa/sherpa-onnx). It has bindings for C#, Swift, Kotlin, C++,
  JavaScript and others. voice.json holds the voice's variety, rhythm and respellings.

Before you share it
  MODEL_CARD says whose voice this is and on what terms. espeak-ng-data is GPL-3.0.
  Tell listeners that the speech is machine-generated.
