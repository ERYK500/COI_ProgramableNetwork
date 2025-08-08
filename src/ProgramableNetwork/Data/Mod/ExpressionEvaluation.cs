using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Entities.Blueprints;
using Mafi.Localization;
using Mafi.Unity.UiToolkit.Component;

namespace ProgramableNetwork.Data.Mod.ExpressionEvaluation {
#if DEV_ONLY
  public static class Testing {
    internal const bool LOG_IL_INIT = false;
    internal const bool LOG_IL_ASM = false;
    internal const bool LOG_IL_DASM = false;
    internal const bool LOG_EXPR_INIT = false;
    internal const bool LOG_EXPR_PRSR = false;
    internal const bool LOG_EXPR_ASM_PRE_NOP = false;
    internal const bool LOG_EXPR_ASM_NOP_OPT = false;
    internal const bool LOG_EXPR_ASM_OUT = true;
    private static readonly Lyst<Fix32[]> TestArgs = [];
    private const int ENTRY_COUNT = 1024;
    private const int ARG_VAL_RAMP = 8;
    private const int ARG_LIMIT = 8;
    static Testing(){
      var rng = new Random(); string str = "Printing the contents of 'TestArgs': {\n";
      byte[] arr = new byte[ARG_LIMIT * 4];
      TestArgs.Count = ENTRY_COUNT + 1;
      for (int eIdx = 0; eIdx < ENTRY_COUNT; eIdx++) {
        rng.NextBytes(arr);
        uint idx = 0, scale = (uint)4.Min((eIdx / ARG_VAL_RAMP)+ 1);
        var tmp0 = arr.Take(ARG_LIMIT * (int)scale).Select(b => (int)b).GroupBy(_ => idx++ / scale);
        var tmp1 = tmp0.Select(g => Fix32.FromRaw(g.Aggregate((a, b) => (a << 8)| b) * (((eIdx < (3 * ARG_VAL_RAMP)) && ((uint)arr[ARG_LIMIT + g.Key] & 1) != 0) ? -1 : 1)));
        TestArgs[eIdx] = [.. tmp1];
        if (eIdx < 64) str += $"\t[{eIdx}] = [{tmp1.Select(f => f.ToString()).JoinStrings(", ")}],\n";
      }
      Log.Info(str + "\t...\n}");
    }
    public static void RunTests() {
      uint[] passesAndFails = [0, 0];
      Lyst<Test> tests = [
        // Miscellaneous tests
        new Test(                   "$",      0,   0,   0, "Found unknown token: '$'"),
        // Standalone constants
        new Test(                    "",      0,   0,   1, (Fix32[] args) => Fix32.Zero),
        new Test(                   "0",      0,   0,   1, (Fix32[] args) => Fix32.Zero),
        new Test(                 "- 4",      0,   0,   0, "Stack underflow (stack depth would be < 0), after token: '-' !"),
        new Test(                  "-4",      0,   0,   1, (Fix32[] args) => -Fix32.Four),
        new Test(                "5. 4",      0,   0,   0, "There are excess variables on the stack remaining after the end of the expression!"),
        new Test(                "5 .4",      0,   0,   0, "There are excess variables on the stack remaining after the end of the expression!"),
        //new Test(                  ".4",      0,   0,   1, (Fix32[] args) => Fix32.FromFloat(.4f)), // TODO: fix this to parse this as `0.4` & not `4`
        new Test(                 "5.4",      0,   0,   1, (Fix32[] args) => Fix32.FromFloat(5.4f)),
        // Standalone arguments
        new Test(                   "X",      0,   0,   0, "Found unknown token: 'X'"),
        new Test(                   "X",      1,   0,  64, (Fix32[] args) => args[0]),
        new Test(                   "A",      1,   0,   0, "Found unknown token: 'A'"),
        new Test(                   "A",      2,   0,  64, (Fix32[] args) => args[1]),
        new Test(                   "B",      2,   0,   0, "Found unknown token: 'B'"),
        new Test(                   "B",      3,   0,  64, (Fix32[] args) => args[2]),
        new Test(                   "C",      3,   0,   0, "Found unknown token: 'C'"),
        new Test(                   "C",      4,   0,  64, (Fix32[] args) => args[3]),
        new Test(                   "D",      4,   0,   0, "Found unknown token: 'D'"),
        new Test(                   "D",      5,   0,  64, (Fix32[] args) => args[4]),
        new Test(                   "E",      5,   0,   0, "Found unknown token: 'E'"),
        new Test(                   "E",      6,   0,  64, (Fix32[] args) => args[5]),
        new Test(                   "F",      6,   0,   0, "Found unknown token: 'F'"),
        new Test(                   "F",      7,   0,  64, (Fix32[] args) => args[6]),
        new Test(                   "G",      7,   0,   0, "Found unknown token: 'G'"),
        new Test(                   "G",      8,   0,  64, (Fix32[] args) => args[7]),
        new Test(                   "H", 0xFFFF,   0,   0, "Found unknown token: 'H'"),
        new Test(                   "J", 0xFFFF,   0,   0, "Found unknown token: 'J'"),
        new Test(                   "K", 0xFFFF,   0,   0, "Found unknown token: 'K'"),
        new Test(                   "L", 0xFFFF,   0,   0, "Found unknown token: 'L'"),
        new Test(                   "M", 0xFFFF,   0,   0, "Found unknown token: 'M'"),
        new Test(                   "N", 0xFFFF,   0,   0, "Found unknown token: 'N'"),
        new Test(                   "O", 0xFFFF,   0,   0, "Found unknown token: 'O'"),
        new Test(                   "P", 0xFFFF,   0,   0, "Found unknown token: 'P'"),
        new Test(                   "Q", 0xFFFF,   0,   0, "Found unknown token: 'Q'"),
        new Test(                   "R", 0xFFFF,   0,   0, "Found unknown token: 'R'"),
        new Test(                   "S", 0xFFFF,   0,   0, "Found unknown token: 'S'"),
        new Test(                   "T", 0xFFFF,   0,   0, "Found unknown token: 'T'"),
        new Test(                   "U", 0xFFFF,   0,   0, "Found unknown token: 'U'"),
        new Test(                   "V", 0xFFFF,   0,   0, "Found unknown token: 'V'"),
        new Test(                   "W", 0xFFFF,   0,   0, "Found unknown token: 'W'"),
        new Test(                   "Y", 0xFFFF,   0,   0, "Found unknown token: 'Y'"),
        new Test(                   "Z", 0xFFFF,   0,   0, "Found unknown token: 'Z'"),
        // Single operators
        new Test(                   "+",      0,   1,   0, "Stack underflow (stack depth would be < 0), after token: '+' !"),
        new Test(                 "X +",      1,   1,   0, "Stack underflow (stack depth would be < 0), after token: '+' !"),
        new Test(               "X A +",      2,   1,  64, (Fix32[] args) => args[0] + args[1]),
        new Test(               "X A -",      2,   1,  64, (Fix32[] args) => args[0] - args[1]),
        new Test(               "X A *",      2,   1,  64, (Fix32[] args) => args[0] * args[1]),
        new Test(               "X A /",      2,   1,  64, (Fix32[] args) => args[0] / args[1]),
        new Test(               "X A %",      2,   1,  64, (Fix32[] args) => args[0] % args[1]),
        new Test(               "X A ^",      2,   1,  16, (Fix32[] args) => args[0].Pow(args[1])),
        new Test(             "X A log",      2,   1,  16, (Fix32[] args) => args[0].Log(args[1])),
        new Test(               "X A |",      2,   1,  64, (Fix32[] args) => Fix32.FromRaw(args[0].RawValue | args[1].RawValue)),
        new Test(               "X A &",      2,   1,  64, (Fix32[] args) => Fix32.FromRaw(args[0].RawValue & args[1].RawValue)),
        new Test(               "X A ~",      2,   1,  64, (Fix32[] args) => Fix32.FromRaw(args[0].RawValue ^ args[1].RawValue)),
        new Test(               "X A <",      2,   1,  64, (Fix32[] args) => ((args[0] <  args[1]) ? 1 : 0).ToFix32()),
        new Test(               "X A =",      2,   1,  64, (Fix32[] args) => ((args[0] == args[1]) ? 1 : 0).ToFix32()),
        new Test(               "X A >",      2,   1,  64, (Fix32[] args) => ((args[0] >  args[1]) ? 1 : 0).ToFix32()),
        new Test(              "X A >=",      2,   1,  64, (Fix32[] args) => ((args[0] >= args[1]) ? 1 : 0).ToFix32()),
        new Test(              "X A !=",      2,   1,  64, (Fix32[] args) => ((args[0] != args[1]) ? 1 : 0).ToFix32()),
        new Test(              "X A <=",      2,   1,  64, (Fix32[] args) => ((args[0] <= args[1]) ? 1 : 0).ToFix32()),
        new Test(             "X A min",      2,   1,  64, (Fix32[] args) => args[0].Min(args[1])),
        new Test(             "X A max",      2,   1,  64, (Fix32[] args) => args[0].Max(args[1])),
        new Test(                  "-u",      1,   1,   0, "Stack underflow (stack depth would be < 0), after token: '-u' !"),
        new Test(                "X -u",      1,   1,  64, (Fix32[] args) => -args[0]),
        new Test(                "X ~u",      1,   1,  64, (Fix32[] args) => Fix32.FromRaw(~args[0].RawValue)),
        new Test(             "X floor",      1,   1,  64, (Fix32[] args) => args[0].Floored()),
        new Test(             "X round",      1,   1,  64, (Fix32[] args) => args[0].Rounded()),
        new Test(              "X ceil",      1,   1,  64, (Fix32[] args) => args[0].ToIntCeiled().ToFix32()),
        new Test(              "X sqrt",      1,   1,  64, (Fix32[] args) => args[0].Sqrt()),
        new Test(               "X exp",      1,   1,  64, (Fix32[] args) => args[0].Exp()),
        new Test(                "X ln",      1,   1,  64, (Fix32[] args) => args[0].Log()),
        new Test(               "X sin",      1,   1,  64, (Fix32[] args) => args[0].Sin()),
        new Test(               "X cos",      1,   1,  64, (Fix32[] args) => args[0].Cos()),
        new Test(               "X tan",      1,   1,  64, (Fix32[] args) => args[0].Tan()),
        new Test(              "X sinh",      1,   1,  64, (Fix32[] args) => args[0].Sinh()),
        new Test(              "X cosh",      1,   1,  64, (Fix32[] args) => args[0].Cosh()),
        new Test(              "X tanh",      1,   1,  64, (Fix32[] args) => args[0].Tanh()),
        new Test(              "X atan",      1,   1,  64, (Fix32[] args) => args[0].Atan()),
        // Simple equations
        new Test(             "X A + *",      2,   2,   0, "Stack underflow (stack depth would be < 0), after token: '*' !"),
        new Test(           "X A B + +",      3,   2,  64, (Fix32[] args) => args[0] + args[1] + args[2]),
        new Test(           "X A B - +",      3,   2,  64, (Fix32[] args) => args[0] + args[1] - args[2]),
        new Test(           "X A B - -",      3,   2,  64, (Fix32[] args) => args[0] - args[1] + args[2]),
        new Test(       "X A B min max",      3,   2,  64, (Fix32[] args) => args[1].Min(args[2]).Max(args[0])),
        new Test(       "X A B max min",      3,   2,  64, (Fix32[] args) => args[1].Max(args[2]).Min(args[0])),
        // Complex equations
        new Test("23 45 + A X max - -u",      2,   4,  64, (Fix32[] args) => -(Fix32.FromInt(23 + 45) - args[0].Max(args[1])))
      ];
      Log.Info("Starting expression assembly & evaluation tests ...");
      var watch = Stopwatch.StartNew();
      foreach (Test test in tests) {
        var (Success, Message) = test.RunTest();
        Log.Info(Message);
        passesAndFails[Success ? 1 : 0]++;
      }
      watch.Stop();
      Log.Info($"Total testing statistics: {passesAndFails[1]} passes / {passesAndFails[0]} fails out of a total of {tests.Count} tests, in {watch.ElapsedMilliseconds}ms.");
    }
    private readonly struct Test {
      public readonly string Expression;
      public readonly uint ParamCount;
      public readonly int MaxComplexity;
      public readonly object Expect;
      public readonly int TestCount;
      public Test(string expression, uint paramCount, int maxComplexity = int.MaxValue, int testCount = 0, object expect = null) {
        Expression = expression; ParamCount = (uint)ARG_LIMIT.Min((int)paramCount); MaxComplexity = maxComplexity; Expect = expect; TestCount = testCount.Min(TestArgs.Count);
      }
      public (bool Success, string Message) RunTest() {
        Expression expr = null; string successString = $"Expression '{Expression}' has passed the test!";
        try {
          expr = ExpressionEvaluation.Expression.CreateExpression(Expression, ParamCount, MaxComplexity);
          if (Expect is not Func<Fix32[], Fix32> func) return (false, $"Expression '{Expression}' should have failed to compile!");
          for (uint i = 0; i < TestCount; i++) {
            var argArr = TestArgs[i].Take((int)ParamCount);
            Fix32 res = expr.Evaluate(argArr), expRes = func([.. argArr]);
            if (res != expRes) {
              return (false, $"Expression '{Expression}' failed on test {i}, because '{res} != {expRes}' !");
            }
          }
          return (true, successString);
        /*} catch (TargetInvocationException) {
          expr?.GetIL.PrintILinLog($"Printing the contents of the IL code of the expression '{Expression}':\n");
          throw;
        } catch (ArgumentNullException) {
          throw;
        } catch (ArgumentException) {
          expr?.GetIL.PrintILinLog($"Printing the contents of the IL code of the expression '{Expression}':\n");
          throw;
        } catch (TypeInitializationException) {
          throw;
        } catch (InvalidOperationException) {
          throw;
        } catch (KeyNotFoundException) {
          throw;
        } catch (NullReferenceException) {
          throw;*/
        } catch (Exception ex) {
          if (Expect is not string errMessage) return (false, $"Expression '{Expression}' should have compiled! Instead it thrown the following error message: '{ex.Message}'.");
          bool success = ex.Message == errMessage;
          return (success, success ? successString : $"Expression '{Expression}' failed to compile for the wrong reason: '{errMessage}' (should have failed for '{ex.Message}')!");
        }
      }
    }
  }
#endif
  ///<summary>The class responsible for compiling & storing simple mathematical & programming expressions on only Fix32 variables.</summary>
  public class Expression {
    ///<summary>A private field that contains the compiled method, that performs the operation it was created to perform.</summary>
    private readonly Option<DynamicMethod> m_dMeth;
    ///<summary>A private field that contains the IL sequence of this expression.</summary>
    private readonly Lyst<(OpCode OpCode, object Operand)> m_IL;
    ///<summary>The total complexity score for this expression.</summary>
    public readonly int Complexity;
    ///<summary>The constructor used when the compilation of the expression was not possible.</summary>
    private Expression(int complexity) {
      m_dMeth = Option<DynamicMethod>.None;
      m_IL = [];
      Complexity = complexity;
    }
    ///<summary>The constructor used when the compilation of the expression was successful.</summary>
    private Expression(Lyst<(OpCode OpCode, object Operand)> IL, uint paramCount, int complexity) {
      var Fix32 = typeof(Fix32); ILParser gen = new(IL);
      if (Testing.LOG_EXPR_ASM_OUT)
        #pragma warning disable CS0162
        gen.PrintILinLog($"Creating a new Fix32({"Fix32".Repeat((int)paramCount).JoinStrings(", ")}) dynamic method with the following assembly:\n");
        #pragma warning restore CS0162
      m_dMeth = gen.MakeDynamicMethod(Fix32, Fix32.Repeat((int)paramCount));
      m_IL = IL;
      Complexity = complexity;
    }
    ///<summary>The method that's used to evaluate this expression (assuming that it was compiled successfully).</summary>
    public Fix32 Evaluate(IEnumerable<Fix32> arguments) {
      return m_dMeth.ValueOrNull switch {
        DynamicMethod dMeth => (Fix32)dMeth.Invoke(null, [.. arguments]),
        _ => throw new Exception("Attempted to invoke an expression that's more complicated than was allowed!"),
      };
    }
    ///<summary>A property that retrieves the IL sequence of this expression.</summary>
    internal ILParser GetIL {
      get => new(m_IL);
    }
    ///<summary>A property that returns true if the expression was compiled successfully.</summary>
    public bool IsValid {
      get => m_dMeth.HasValue;
    }
    ///<summary>The table that contains all available operators, their complexities, argument count and their IL sequences themselves.</summary>
    private static readonly Dict<string, (int Complexity, bool IsBinary, Lyst<(OpCode OpCode, object Operand)> IL)> OperatorCostTable;
    ///<summary>The IL sequence that is used to end an operator sequence.</summary>
    private static readonly Lyst<(OpCode OpCode, object Operand)> EndIL;
    static Expression() {
      var Fix32 = typeof(Fix32);
      #if DISABLE_COMPILED_FUNCTION_ERRORS
      // Function that allows to somewhat safely remove a function call from an IL sequence
      void RemFuncCall(ref Lyst<(OpCode OpCode, object Operand)> IL, ref int i) {
        int relStackHeight = 0;
        do {
          if (IL[i].OpCode.FlowControl == FlowControl.Call) {
            MethodBase mBase = (MethodBase)IL[i].Operand;
            int dec = ((mBase as MethodInfo)?.ReturnType != typeof(void)) ? 1 : 0;
            relStackHeight -= dec;
            int inc = mBase.GetParameters().Count() + (!mBase.IsStatic ? 1 : 0);
            relStackHeight += inc;
            #pragma warning disable CS0162
            if (Testing.LOG_EXPR_INIT) Log.Info($"For a call instruction to method '{mBase.Name}' removed {dec} & added {inc} ({inc - dec}) from/to the stack tracker, which puts it at {relStackHeight}.");
            #pragma warning restore CS0162
          } else {
            int dec = IL[i].GetILInstructionPushCount();
            relStackHeight -= dec;
            int inc = IL[i].GetILInstructionPopCount();
            relStackHeight += inc;
            #pragma warning disable CS0162
            if (Testing.LOG_EXPR_INIT) Log.Info($"For instruction {IL[i].OpCode} removed {dec} & added {inc} ({inc - dec}) from/to the stack tracker, which puts it at {relStackHeight}.");
            #pragma warning restore CS0162
          }
          IL.RemoveAt(i--);
        } while (relStackHeight > 0);
      }
      #endif
      // Binary operator opening IL sequence
      Lyst<(OpCode OpCode, object Operand)> BinOpBegIL; {
        var Fix32val = Fix32.GetField("RawValue");
        BinOpBegIL = [
          (OpCodes.Ldarg, (short)0),
          (OpCodes.Ldfld, Fix32val),
          (OpCodes.Ldarg, (short)1),
          (OpCodes.Ldfld, Fix32val)
        ];
      }
      // Unary operator opening IL sequence
      var UnOpBegIL = BinOpBegIL.Take(2);
      // Raw value to double IL sequence
      Lyst<(OpCode OpCode, object Operand)> RawToDouble = [
        (OpCodes.Conv_R8, null),
        (OpCodes.Ldc_R4, 1024f),
        (OpCodes.Conv_R8, null),
        (OpCodes.Div, null)
      ];
      // Silent double to raw value
      Lyst<(OpCode OpCode, object Operand)> DoubleToRaw; {
        DoubleToRaw = new ILParser(Fix32.GetMethod("FromDouble")).IL;
        DoubleToRaw.ChangeCount(DoubleToRaw.Count - 2);
        int lastLdArgIdx = -1;
        for (int i = 0; i < DoubleToRaw.Count; i++) {
          var entry = DoubleToRaw[i];
          #if DISABLE_COMPILED_FUNCTION_ERRORS
          if (entry.OpCode.FlowControl == FlowControl.Call) {
            MethodBase mBase = (MethodBase)entry.Operand;
            if (mBase.Name == "Error") RemFuncCall(ref DoubleToRaw, ref i);
          }
          #endif
          if ((entry.OpCode == ILParser.Label) || (entry.OpCode.FlowControl == FlowControl.Branch) || (entry.OpCode.FlowControl == FlowControl.Cond_Branch)) {
            DoubleToRaw[i] = (DoubleToRaw[i].OpCode, "SilentFromDouble:" + ((string)entry.Operand).Split([':']).Last());
          }
          if (entry.OpCode == OpCodes.Ret) {
            var tmp = DoubleToRaw[i - 1];
            if (tmp.OpCode == OpCodes.Ldsfld) {
              FieldInfo fInfo = (FieldInfo)tmp.Operand;
              if (fInfo.Name == "Zero") {
                tmp.OpCode = OpCodes.Ldc_I4_0;
                tmp.Operand = null;
              } else {
                tmp.OpCode = OpCodes.Ldc_I4;
                tmp.Operand = ((Fix32)fInfo.GetValue(null)).RawValue;
              }
              DoubleToRaw.Insert(i - 1, (OpCodes.Pop, null));
              DoubleToRaw[i++] = tmp;
            }
            DoubleToRaw[i] = (OpCodes.Br, "SilentFromDouble:ret");
          }
          if (entry.OpCode == OpCodes.Ldloc_0) {
            DoubleToRaw.RemoveAt(i -= 2);
            DoubleToRaw[i++] = (OpCodes.Pop, null);
            DoubleToRaw[i] = (OpCodes.Ldc_I4_0, null);
          }
          if (entry.OpCode == OpCodes.Ldarg_0) {
            lastLdArgIdx = i;
            DoubleToRaw[i] = (OpCodes.Dup, null);
          }
          if (entry.OpCode == OpCodes.Starg_S) {
            DoubleToRaw.RemoveAt(lastLdArgIdx);
            DoubleToRaw.RemoveAt(--i); i--;
          }
        }
        DoubleToRaw.RemoveAt(lastLdArgIdx);
        DoubleToRaw.Add((ILParser.Label, "SilentFromDouble:ret"));
        #pragma warning disable CS0162
        if (Testing.LOG_EXPR_INIT) new ILParser(DoubleToRaw).PrintILinLog("Printing the IL sequence of the silent version of 'Mafi.Fix32.FromDouble':\n");
        #pragma warning restore CS0162
      }
      // Operator ending sequence
      EndIL = [
        //(OpCodes.Newobj, Fix32.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(int)], null)),
        (OpCodes.Call, Fix32.GetMethod("FromRaw")),
        (OpCodes.Ret, null)
      ];
      // Generate IL sequence for simple unary operator
      Lyst<(OpCode OpCode, object Operand)> GetILForSimpleUnOp(OpCode op, object operand = null) {
        return [.. UnOpBegIL, (op, operand)]; // Append the specified instruction to the unary operation header
      }
      // Generate IL sequence for simple binary operator
      Lyst<(OpCode OpCode, object Operand)> GetILForSimpleBinOp(OpCode op, object operand = null) {
        return [.. BinOpBegIL, (op, operand)]; // Append the specified instruction to the binary operation header
      }
      // Generate IL sequence for a comparison binary operator
      Lyst<(OpCode OpCode, object Operand)> GetILForCompareBinOp(OpCode op, bool invert = false) {
        var IL = GetILForSimpleBinOp(op); // Create a simple binary operation's header with the provided opcode
        if (invert) { // If the instruction must invert the opcode, because an inverted one doesn't exist
          IL.Add((OpCodes.Neg, null)); // Negate & increment the value resulting from the comparison:
          IL.Add((OpCodes.Ldc_I4_1, null)); // If result is 0 => (-0) + 1 ==  0 + 1 == 1
          IL.Add((OpCodes.Add, null));      // If result is 1 => (-1) + 1 == -1 + 1 == 0
        }
        IL.Add((OpCodes.Ldc_I4_S, (byte)10)); // Shift the result into place, such that it becomes a Fix32 `1` value
        IL.Add((OpCodes.Shl, null));
        return IL;
      }
      // Generate IL sequence for a selection binary operator
      Lyst<(OpCode OpCode, object Operand)> GetILForSelectionBinOp(OpCode op, string opStr) {
        var IL = GetILForSimpleBinOp(op, opStr + ":else"); // Start with creating a comparison using a conditional branch, that jumps if the condition is not met
        IL.AddRange(BinOpBegIL.Skip(2));           // Insert the sequence that fetches the if condition is true value
        IL.Add((OpCodes.Br_S, opStr + ":ret"));    // Add an unconditional jump to the end of this IL sequence
        IL.Add((ILParser.Label, opStr + ":else")); // Add 'else' label
        IL.AddRange(BinOpBegIL.Take(2));           // Insert the sequence that fetches the if condition is false value
        IL.Add((ILParser.Label, opStr + ":ret"));  // Add end of IL sequence label
        return IL;
      }
      // Generate IL sequence for a rounding unary operator
      Lyst<(OpCode OpCode, object Operand)> GetILForRoundingUnOp(int offset = 0) {
        Lyst<(OpCode OpCode, object Operand)> IL = [
          // Start with a unary operation beginning sequence, and mask the result to just the integer part
          .. UnOpBegIL, (OpCodes.Ldc_I4, ~1023), (OpCodes.And, null)
        ];
        if (offset != 0) { // If the provided offset isn't '0' (so it's not floor rounding)
          IL.Insert(2, (OpCodes.Ldc_I4, offset)); // Add the offset, before the masking operation
          IL.Insert(3, (OpCodes.Add, null));
        }
        return IL;
      }
      // Generate IL sequence for binary operator,
      // by borrowing code from some other already compiled method
      Lyst<(OpCode OpCode, object Operand)> GetILForAdvancedBinOp(MethodInfo methodInfo, string opStr) {
        var IL = new ILParser(methodInfo).IL;
        //if (!methodInfo.IsStatic) {
        //  ;
        //}
        IL.PopLast(); // Remove the ret IL instruction from the very end of the sequence
        if (methodInfo.ReturnType == Fix32) IL.PopLast(); // Remove the newobj IL instruction from before the ret instruction
        int i = 0;
        while (i < IL.Count) {
          var entry = IL[i];
          IL[i] = entry.WidenLocAndArgInstructions(); // Widen the instruction to make it easier to work with instructions using local & argument access opcodes
          if (IL[i].OpCode.FlowControl == FlowControl.Call) { // Handle calls to functions that need to be fixed to use ints instead of Fix32
            MethodBase mBase = (MethodBase)entry.Operand;
            MethodInfo mInfo = mBase as MethodInfo;
            switch (mBase.Name) {
              case "get_IsZero": {
                IL[--i] = IL[i++].UnAddrInstr().WidenLocAndArgInstructions();
                IL.Insert(i++, BinOpBegIL[1]);
                IL.Insert(i++, (OpCodes.Ldc_I4_0, null));
                switch (IL[i + 1].OpCode) {
                  case OpCode op when op == OpCodes.Brtrue: entry = IL[i + 1] = (OpCodes.Beq, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brfalse: entry = IL[i + 1] = (OpCodes.Bne_Un, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brtrue_S: entry = IL[i + 1] = (OpCodes.Beq_S, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brfalse_S: entry = IL[i + 1] = (OpCodes.Bne_Un_S, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  default: IL[i] = (OpCodes.Ceq, null); break;
                } break;
              }
              case "get_IsNegative": {
                IL[--i] = IL[i++].UnAddrInstr().WidenLocAndArgInstructions();
                IL.Insert(i++, BinOpBegIL[1]);
                IL.Insert(i++, (OpCodes.Ldc_I4_0, null));
                switch (IL[i + 1].OpCode) {
                  case OpCode op when op == OpCodes.Brtrue: entry = IL[i + 1] = (OpCodes.Blt, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brfalse: entry = IL[i + 1] = (OpCodes.Bge, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brtrue_S: entry = IL[i + 1] = (OpCodes.Blt_S, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  case OpCode op when op == OpCodes.Brfalse_S: entry = IL[i + 1] = (OpCodes.Bge_S, IL[i + 1].Operand); IL.RemoveAt(i); break;
                  default: IL[i] = (OpCodes.Clt, null); break;
                } break;
              }
              case "op_UnaryNegation": {
                IL.Insert(i++, BinOpBegIL[1]);
                IL[i++] = (OpCodes.Neg, null);
                IL.Insert(i, EndIL[0]);
                break;
              }
              #if DISABLE_COMPILED_FUNCTION_ERRORS
              case "Error": {
                RemFuncCall(ref IL, ref i);
                break;
              }
              #endif
              default: if (mBase.GetParameters().Any(p => p.ParameterType == Fix32) ||
                  ((!mBase.IsStatic) && mInfo.ReflectedType == Fix32) ||
                  ((mInfo is not null) && (mInfo.ReturnType == Fix32)))
                Log.Info($"The IL sequence needs to emulate the method '{mBase.Name}' (of type '{mBase.ReflectedType}'), which currently is not supported!!!");
                break;
            }
          }
          // Rename branches from the original method's IL sequence to match the current sequence's name
          if ((entry.OpCode == ILParser.Label) || (entry.OpCode.FlowControl == FlowControl.Branch) || (entry.OpCode.FlowControl == FlowControl.Cond_Branch)) {
            IL[i] = (IL[i].OpCode, opStr + ':' + ((string)entry.Operand).Split([':']).Last());
          }
          if (entry.OpCode == OpCodes.Ret) { // Change function returns into branches to jump to the end of the current sequence sequence
            var tmp = IL[i - 1];
            if (tmp.OpCode == OpCodes.Ldsfld) {
              FieldInfo fInfo = (FieldInfo)tmp.Operand;
              if (fInfo.Name == "Zero") {
                tmp.OpCode = OpCodes.Ldc_I4_0;
                tmp.Operand = null;
              } else {
                tmp.OpCode = OpCodes.Ldc_I4;
                tmp.Operand = ((Fix32)fInfo.GetValue(null)).RawValue;
              }
              IL[i - 1] = tmp;
            }
            IL[i] = (OpCodes.Br, opStr + ":ret");
          }
          i++;
        }
        IL.Add((ILParser.Label, opStr + ":ret")); // Add the "return" label to the end of the sequence 
        #pragma warning disable CS0162
        if (Testing.LOG_EXPR_INIT) new ILParser(IL).PrintILinLog($"Prepared a new IL sequence for operator sequence {opStr} (from method {methodInfo.Name})\n");
        #pragma warning restore CS0162
        return IL;
      }
      // Generate IL sequence for unary operator,
      // by borrowing code from some other already compiled method for double types
      Lyst<(OpCode OpCode, object Operand)> GetILForBorrowDoubleUnOp(string name) {
        var Fix32ToDouble = Fix32.GetMethod("ToDouble");
        Type math = typeof(double).Module.GetTypes().Where(t => t.Name == "Math").First();
        Lyst<(OpCode OpCode, object Operand)> IL = [
          .. UnOpBegIL,   // Beginning sequence
          .. RawToDouble, // Convert the acquired value to a double
          (OpCodes.Call, math.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, [typeof(double)], null)), // Call the method provided 
          .. DoubleToRaw  // Convert the resulting value back to an raw Fix32 integer value
        ];
        return IL;
      }
      // Generate IL sequence for binary operator,
      // by borrowing code from some other already compiled method for double types
      Lyst<(OpCode OpCode, object Operand)> GetILForBorrowDoubleBinOp(string name)
      {
        var Fix32ToDouble = Fix32.GetMethod("ToDouble");
        Type math = typeof(double).Module.GetTypes().Where(t => t.Name == "Math").First();
        Lyst<(OpCode OpCode, object Operand)> IL = [
          .. BinOpBegIL,  // Beginning sequence
          .. RawToDouble, // Convert the second acquired value to a double
          (OpCodes.Call, math.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, [typeof(double), typeof(double)], null)), // Call the method provided 
          .. DoubleToRaw  // Convert the resulting value back to an raw Fix32 integer value
        ];
        IL.InsertRange(2, RawToDouble); // Convert the first acquired value to a double
        return IL;
      }
      // TMP division handling code
      Lyst<(OpCode OpCode, object Operand)> div; {
        div = [
          BinOpBegIL[0],
          BinOpBegIL[1],
          EndIL[0],
          BinOpBegIL[2],
          BinOpBegIL[3],
          EndIL[0],
          (OpCodes.Call, Fix32.GetMethod("op_Division", [typeof(Fix32), typeof(Fix32)])),
          BinOpBegIL[1]
        ];
      }
      // Populate the global operator table
      OperatorCostTable = new() {
        {"+", (1, true, GetILForSimpleBinOp(OpCodes.Add))},
        {"-", (1, true, GetILForSimpleBinOp(OpCodes.Sub))},
        {"*", (1, true, GetILForAdvancedBinOp(Fix32.GetMethod("op_Multiply", [typeof(Fix32), typeof(Fix32)]), "op_*_IL_sequence"))},
        {"/", (1, true, div/*GetILForAdvancedBinOp(Fix32.GetMethod("op_Division", [typeof(Fix32), typeof(Fix32)]), "op_/_IL_sequence")*/)},
        {"%", (1, true, GetILForSimpleBinOp(OpCodes.Rem))},
        {"^", (1, true, GetILForBorrowDoubleBinOp("Pow"))},
        {"log", (1, true, GetILForBorrowDoubleBinOp("Log"))},
        {"|", (1, true, GetILForSimpleBinOp(OpCodes.Or))},
        {"&", (1, true, GetILForSimpleBinOp(OpCodes.And))},
        {"~", (1, true, GetILForSimpleBinOp(OpCodes.Xor))},
        {"<", (1, true, GetILForCompareBinOp(OpCodes.Clt))},
        {"=", (1, true, GetILForCompareBinOp(OpCodes.Ceq))},
        {">", (1, true, GetILForCompareBinOp(OpCodes.Cgt))},
        {">=", (1, true, GetILForCompareBinOp(OpCodes.Clt, true))},
        {"!=", (1, true, GetILForCompareBinOp(OpCodes.Ceq, true))},
        {"<=", (1, true, GetILForCompareBinOp(OpCodes.Cgt, true))},
        {"min", (1, true, GetILForSelectionBinOp(OpCodes.Ble_S, "min_IL_sequence"))},
        {"max", (1, true, GetILForSelectionBinOp(OpCodes.Bge_S, "max_IL_sequence"))},
        {"-u", (1, false, GetILForSimpleUnOp(OpCodes.Neg))},
        {"~u", (1, false, GetILForSimpleUnOp(OpCodes.Not))},
        {"floor", (1, false, GetILForRoundingUnOp())},
        {"round", (1, false, GetILForRoundingUnOp(512))},
        {"ceil", (1, false, GetILForRoundingUnOp(1023))},
        {"sqrt", (1, false, GetILForBorrowDoubleUnOp("Sqrt"))},
        {"exp", (1, false, GetILForBorrowDoubleUnOp("Exp"))},
        {"ln", (1, false, GetILForBorrowDoubleUnOp("Log"))},
        {"sin", (1, false, GetILForBorrowDoubleUnOp("Sin"))},
        {"cos", (1, false, GetILForBorrowDoubleUnOp("Cos"))},
        {"tan", (1, false, GetILForBorrowDoubleUnOp("Tan"))},
        {"sinh", (1, false, GetILForBorrowDoubleUnOp("Sinh"))},
        {"cosh", (1, false, GetILForBorrowDoubleUnOp("Cosh"))},
        {"tanh", (1, false, GetILForBorrowDoubleUnOp("Tanh"))},
        {"atan", (1, false, GetILForBorrowDoubleUnOp("Atan"))},
      };
    #if DEV_ONLY
    if (Testing.LOG_EXPR_INIT) {
      #pragma warning disable CS0162
      foreach (var entry in OperatorCostTable) new ILParser(entry.Value.IL).PrintILinLog($"IL code for {(entry.Value.IsBinary ? "binary" : "unary")} operator {entry.Key} (which has a complexity of {entry.Value.Complexity}):\n");
      #pragma warning restore CS0162
    }
    #endif
    }
    ///<summary>The method that parses RPN expressions (that only use constant numbers, arguments and the available operators)<br/>
    ///and outputs the list of tokens that when compiled, perform the desired calculation.</summary>
    private static (int Complexity, Lyst<ExprToken> Tokens) ParseRPNExpression(string expression, uint argCount) {
      uint stackDepth = 0;
      var numRegex = new Regex(@"-?[0-9]+(?:[.,][0-9]+)?");
      var sepRegex = new Regex(@"[.,]");
      (int Complexity, Lyst<ExprToken> Tokens) result = default;
      result.Tokens = [];
      foreach (string str in expression.Split([' ']).Where(str => str != "")) {
        var opN = OperatorCostTable.GetValueOrNull(str);
        if (opN is not null) {
          var op = opN ?? default;
          if (op.IsBinary) {
            if (stackDepth < 2) {
              throw new Exception($"Stack underflow (stack depth would be < 0), after token: '{str}' !");
            }
            result.Tokens.Add(new ExprToken((str, true, op.IL)));
            result.Complexity += op.Complexity;
            stackDepth--;
            continue;
          }
          if (stackDepth < 1) {
            throw new Exception($"Stack underflow (stack depth would be < 0), after token: '{str}' !");
          }
          result.Tokens.Add(new ExprToken((str, false, op.IL)));
          result.Complexity += op.Complexity;
          continue;
        }
        var paramIdx = ExprToken.GetParamIdx(str);
        if ((paramIdx is not null) && (paramIdx < argCount)) {
          result.Tokens.Add(new ExprToken(str[0]));
          stackDepth++;
          continue;
        }
        var num = numRegex.Match(str);
        if (num.Success) {
          string tmp = sepRegex.Replace(num.Groups[0].Value, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
          result.Tokens.Add(new ExprToken(Fix32.FromDouble(double.Parse(tmp))));
          stackDepth++;
          continue;
        }
        throw new Exception($"Found unknown token: '{str}'");
      }
      if (stackDepth > 1) {
        throw new Exception($"There are excess variables on the stack remaining after the end of the expression!");
      }
      if (result.Tokens.Count == 0) {
        result.Tokens.Add(new ExprToken(Fix32.Zero));
      }
      return result;
    }
    ///<summary>The method that takes the list of tokens and assembles them into the IL sequence,<br/>
    ///that perform calculation it was encoded to perform.</summary>
    private static Lyst<(OpCode OpCode, object Operand)> AssembleTokens(Lyst<ExprToken> tokens, uint argCount) {
      var Fix32 = typeof(Fix32); int operationCount = 0;
      (OpCode, object) nop = (OpCodes.Nop, null);
      (OpCode, object) ldFix32Val = (OpCodes.Ldfld, Fix32.GetField("RawValue"));
      Lyst<ExprToken> stack = [];
      (OpCode OpCode, object Operand) getLdArgIL(int argIdx) {
        return argIdx switch {
          0 => (OpCodes.Ldarg_0, null),
          1 => (OpCodes.Ldarg_1, null),
          2 => (OpCodes.Ldarg_2, null),
          3 => (OpCodes.Ldarg_3, null),
          int n when (4 <= n) && (n <= 255) => ((OpCode, object))(OpCodes.Ldarg_S, (byte)argIdx),
          _ => ((OpCode, object))(OpCodes.Ldarg, (short)argIdx),
        };
      }
      (OpCode OpCode, object Operand) getLdLocIL(int argIdx) {
        return argIdx switch {
          0 => (OpCodes.Ldloc_0, null),
          1 => (OpCodes.Ldloc_1, null),
          2 => (OpCodes.Ldloc_2, null),
          3 => (OpCodes.Ldloc_3, null),
          int n when (4 <= n) && (n <= 255) => ((OpCode, object))(OpCodes.Ldloc_S, (byte)argIdx),
          _ => ((OpCode, object))(OpCodes.Ldloc, (short)argIdx),
        };
      }
      (OpCode OpCode, object Operand) getStLocIL(int argIdx) {
        return argIdx switch {
          0 => (OpCodes.Stloc_0, null),
          1 => (OpCodes.Stloc_1, null),
          2 => (OpCodes.Stloc_2, null),
          3 => (OpCodes.Stloc_3, null),
          int n when (4 <= n) && (n <= 255) => ((OpCode, object))(OpCodes.Stloc_S, (byte)argIdx),
          _ => ((OpCode, object))(OpCodes.Stloc, (short)argIdx),
        };
      }
      Lyst<(OpCode, object)> HandleLdArgument(ExprToken operand, (OpCode OpCode, object Operand) nextInstr, int argNum = 0, (bool Used, bool Modified, int UseCount) argData = default) {
        bool isNextInstrBox = nextInstr.OpCode == OpCodes.Box;
        var LdFromLoc = getLdLocIL(argNum);
        (OpCode, object)[] StAsLocIL = [(OpCodes.Dup, null), getStLocIL(argNum)];
        Lyst<(OpCode Opcode, object Operand)> IL = [];
        if (operand.Value is not null) {
          int value = operand.Value?.RawValue ?? 0;
          if (isNextInstrBox) {
            if (argData.Modified) throw new Exception("Modifying a boxed value is not supported!");
            if ((value > sbyte.MinValue) && (value < sbyte.MaxValue)) {
              IL.AddRange(((OpCode, object)[])[
                (OpCodes.Ldc_I4_S, (byte)value),
                EndIL[0], (OpCodes.Box, Fix32)
              ]);
            } else {
              IL.AddRange(((OpCode, object)[])[
                (OpCodes.Ldc_I4, value),
                EndIL[0], (OpCodes.Box, Fix32)
              ]);
            }
          } else {
            if (argData.Modified && argData.Used) {
              IL.Add(LdFromLoc);
            } else {
              if ((value > sbyte.MinValue) && (value < sbyte.MaxValue)) {
                IL.Add((OpCodes.Ldc_I4_S, (byte)value));
              } else {
                IL.Add((OpCodes.Ldc_I4, value));
              }
              if (argData.Modified) IL.AddRange(StAsLocIL);
            }
          }
        }
        if (operand.Argument is not null) {
          if (argData.Modified && argData.Used) {
            IL.Add(LdFromLoc);
          } else {
            IL.Add(getLdArgIL(operand.ArgIdx ?? 0));
            if (argData.Modified && isNextInstrBox) throw new Exception("Modifying a boxed value is not supported!");
            if (isNextInstrBox) IL.Add((OpCodes.Box, Fix32));
            else IL.Add(ldFix32Val);
            if (argData.Modified) IL.AddRange(StAsLocIL);
          }
        }
        if (operand.Operator is not null) {
          if (argData.Used) {
            IL.Add(LdFromLoc);
            if (isNextInstrBox) IL.AddRange(((OpCode, object)[])[EndIL[0], (OpCodes.Box, Fix32)]);
          } else {
            IL = operand.Operator?.IL;
            if ((argData.UseCount > 1) || argData.Modified) IL.AddRange(StAsLocIL);
            if (isNextInstrBox) IL.AddRange(((OpCode, object)[])[EndIL[0], (OpCodes.Box, Fix32)]);
          }
        }
        return IL;
      }
      Lyst<(OpCode OpCode, object Operand)> PopAndPrepareIL(ExprToken opToken) {
        var currOp = opToken.Operator ?? default;
        uint maxArg = currOp.IsBinary ? 1U : 0U;
        (bool Used, bool Modified, int UseCount)[] argData = (false, false, 0).Repeat((int)maxArg + 1);
        currOp.IL.ForEach(e => {
          if (e.OpCode == OpCodes.Ldarg) {
            int argNum = (short)e.Operand;
            if (argNum > maxArg) throw new Exception($"Encountered illegal request of argument {argNum}, even though the highest argument usable idx should be {maxArg}!");
            argData[argNum].UseCount++;
          }
          if (e.OpCode == OpCodes.Starg) {
            int argNum = (short)e.Operand;
            if (argNum > maxArg) throw new Exception($"Encountered illegal request of argument {argNum}, even though the highest argument usable idx should be {maxArg}!");
            argData[argNum].Modified = true;
          }
        });
        int localsAsArgs = argData.Select(e => e.UseCount > 1).Count();
        ExprToken operand0, operand1 = stack.PopLast();
        if (currOp.IsBinary) operand0 = stack.PopLast();
        else operand0 = operand1;
        Lyst<(OpCode, object operand)> res = [];
        for (int i = 0; i < currOp.IL.Count; i++) {
          (OpCode OpCode, object Operand) entry = currOp.IL[i];
          if (entry.OpCode == OpCodes.Ldarg) {
            int argNum = (short)entry.Operand;
            res.AddRange(HandleLdArgument(argNum == 0 ? operand0 : operand1, currOp.IL[i + 1], argNum, argData[argNum]));
            argData[argNum].Used = true; i++; continue;
          }
          if (entry.OpCode == OpCodes.Starg) {
            int argNum = (short)entry.Operand;
            if (!argData[argNum].Used) throw new Exception($"Attempted to store the argument {argNum} that wasn't loaded first!");
            res.PopLast();
            res.Add(getStLocIL(argNum)); continue;
          }
          if (entry.OpCode == OpCodes.Ldloc) {
            res.Add(getLdLocIL(((short)entry.Operand) + localsAsArgs)); continue;
          }
          if (entry.OpCode == OpCodes.Stloc) {
            res.Add(getStLocIL(((short)entry.Operand) + localsAsArgs)); continue;
          }
          if ((entry.OpCode == ILParser.Label) || (entry.OpCode.FlowControl == FlowControl.Branch) || (entry.OpCode.FlowControl == FlowControl.Cond_Branch)) {
            entry.Operand = $"{operationCount}:" + (string)entry.Operand;
          }
          res.Add(entry);
        }
        operationCount++;
        return res;
      }
      foreach (var token in tokens) {
        //Log.Info($"Stack contents during assembly before handling token: [{token}]:\n{stack.Select(e => e.ToString()).JoinStrings("\n")}");
        if (token.Operator is not null) {
          var op = token.Operator ?? default;
          bool canOptimizeOut = ((!op.IsBinary) ||
            stack[stack.Count - 2].Value is not null) &&
            stack[stack.Count - 1].Value is not null;
          var opIL = PopAndPrepareIL(token);
          if (canOptimizeOut) {
            opIL.AddRange(EndIL);
            var res = (Fix32)new ILParser(opIL).MakeDynamicMethod(Fix32, null).Invoke(null, null);
            stack.Add(new ExprToken(res));
          } else {
            stack.Add(new ExprToken((op.Operator, op.IsBinary, opIL)));
          }
          continue;
        }
        stack.Add(token);
      }
      Lyst<(OpCode OpCode, object Operand)> IL = HandleLdArgument(stack[0], nop);
      IL.AddRange(EndIL);
      ILParser gen;
      #if DEV_ONLY
      if (Testing.LOG_EXPR_ASM_PRE_NOP) {
        #pragma warning disable CS0162
        gen = new(IL);
        gen.PrintILinLog("Assembly pre Nop optimizer:\n");
        #pragma warning restore CS0162
      }
#endif
      { // Nop optimizer
        var branchMap = new Dict<OpCode, OpCode>() {
          { OpCodes.Br_S, OpCodes.Br },
          { OpCodes.Brtrue_S, OpCodes.Brtrue },
          { OpCodes.Brfalse_S, OpCodes.Brfalse },
          { OpCodes.Beq_S, OpCodes.Beq },
          { OpCodes.Bge_S, OpCodes.Bge },
          { OpCodes.Bgt_S, OpCodes.Bgt },
          { OpCodes.Ble_S, OpCodes.Ble },
          { OpCodes.Blt_S, OpCodes.Blt },
          { OpCodes.Bne_Un_S, OpCodes.Bne_Un },
          { OpCodes.Bge_Un_S, OpCodes.Bge_Un },
          { OpCodes.Bgt_Un_S, OpCodes.Bgt_Un },
          { OpCodes.Ble_Un_S, OpCodes.Ble_Un },
          { OpCodes.Blt_Un_S, OpCodes.Blt_Un }
        };
        int idx = 0, addr = 0, j = 0;
        var IL_E = ((IEnumerable<(OpCode OpCode, object Operand)>)IL).Select(instr => new { idx = j++, instr }).ToArray();
        while (idx < IL.Count) {
          var entry = IL[idx];
          /*if ((entry.OpCode.FlowControl == FlowControl.Branch) || (entry.OpCode.FlowControl == FlowControl.Cond_Branch)) {
            string labelName = (string)entry.Operand;
            var searchRes = IL_E.Where(e => (e.instr.OpCode == ILParser.Label) && (e.instr.Operand.GetType() == typeof(string)) && ((string)e.instr.Operand == labelName));
            if (searchRes.Count() == 1) {
              int rel = 0, trg = searchRes.First().idx, startAddr = addr + entry.TotalInstructionLength(); j = idx;
              try {
                if (trg >= idx) while (j < trg) {
                  rel += IL[++j].TotalInstructionLength();
                }
                else while (j > trg) {
                  rel -= IL[--j].TotalInstructionLength();
                }
                if ((rel > sbyte.MinValue) && (rel < sbyte.MaxValue)) {
                  IL[idx] = (branchMap.Where(e => (e.Key == entry.OpCode) || (e.Value == entry.OpCode)).First().Key, labelName);
                } else {
                  IL[idx] = (branchMap.Where(e => (e.Key == entry.OpCode) || (e.Value == entry.OpCode)).First().Value, labelName);
                }
              } catch {}
            }
          }*/
          if (entry.OpCode == OpCodes.Nop) {
            IL.RemoveAt(idx);
          } else {
            idx++; addr += entry.TotalInstructionLength();
          }
        }
      }
      return IL;
    }
    ///<summary>The method that creates an expression from the given input string,<br/>
    ///and compiles it into a method that will perform the desired operation.</summary>
    public static Expression CreateExpression(string expression, uint argCount, int maxComplexity = int.MaxValue) {
      var parseRes = ParseRPNExpression(expression, argCount);
      if (parseRes.Complexity > maxComplexity) {
        return new Expression(parseRes.Complexity);
      }
      #if DEV_ONLY
      if (Testing.LOG_EXPR_PRSR) {
        #pragma warning disable CS0162
        string str = $"Successfully parsed the expression '{expression}' into the following tokens:\n";
        foreach(var token in parseRes.Tokens) {
          str += token.ToString() + '\n';
        }
        Log.Info(str);
        #pragma warning restore CS0162
      }
      #endif
      return new Expression(AssembleTokens(parseRes.Tokens, argCount), argCount, parseRes.Complexity);
    }

    internal static Mafi.Unity.Ui.Library.TableUi CreateOperatorTable() {
      const int headerFontSize = 12, entryFontSize = 10, entryHeight = 15;
      int min = 0, max = 0;
      foreach (var (key, value) in OperatorCostTable) {
        min = Math.Min(value.Complexity, min);
        max = Math.Max(value.Complexity, max);
      }
      int diff = max - min;
      var table = new Mafi.Unity.Ui.Library.TableUi{
        new Mafi.Unity.UiToolkit.Library.Title("Available operator list".AsLoc()),
        new Mafi.Unity.UiToolkit.Library.Row(2) {
          (r) => r.AlignItemsStretch(),
          new Mafi.Unity.UiToolkit.Library.Column() {
            (c) => c.AlignItemsStretch().FlexGrow(1f),
            new Mafi.Unity.Ui.Library.TableUi.MainTableRow {
              (r) => r.JustifyItemsEnd().Height(24).FlexGrow(0f),
              new Mafi.Unity.UiToolkit.Library.Label("Operator".AsLoc())
                .FontBold().FontSize(headerFontSize)
            },
            OperatorCostTable.Keys.Select(e => {
              var label = new Mafi.Unity.UiToolkit.Library.Label(e.AsLoc())
                .FontBold().FontSize(entryFontSize).Height(entryHeight);
              return new Mafi.Unity.Ui.Library.TableUi.CellRow() {
                (r) => r.JustifyItemsEnd(), label
              };
            })
          },
          new Mafi.Unity.UiToolkit.Library.Column() {
            (c) => c.AlignItemsStretch().FlexGrow(1f),
            new Mafi.Unity.Ui.Library.TableUi.MainTableRow {
              (r) => r.JustifyItemsCenter().Height(24).FlexGrow(0f),
              new Mafi.Unity.UiToolkit.Library.Label("Complexity".AsLoc())
                .FontBold().FontSize(headerFontSize)
            },
            OperatorCostTable.Values.Select(e => {
              var label = new Mafi.Unity.UiToolkit.Library.Label(e.Complexity.ToString().AsLoc())
                .FontBold().FontSize(entryFontSize).Height(entryHeight)
                .Color(ColorRgba.FromHsl(Fix32.Third.Lerp(Fix32.Zero, (diff == 0) ? Percent.Fifty :
                  Percent.FromRatio(e.Complexity - min, diff)), Fix32.One, Fix32.Half));  // green -> red gradient based on value
              return new Mafi.Unity.Ui.Library.TableUi.CellRow(1) {
                (r) => r.JustifyItemsCenter(), label
              };
            })
          },
          new Mafi.Unity.UiToolkit.Library.Column() {
            (c) => c.AlignItemsStretch().FlexGrow(1f),
            new Mafi.Unity.Ui.Library.TableUi.MainTableRow {
              (r) => r.Height(24).FlexGrow(0f),
              new Mafi.Unity.UiToolkit.Library.Label("Is binary".AsLoc())
                .FontBold().FontSize(headerFontSize)
            },
            OperatorCostTable.Values.Select(e => {
              var label = new Mafi.Unity.UiToolkit.Library.Label((e.IsBinary ? "✓" : "✗").AsLoc())
                .FontBold().FontSize(entryFontSize).Height(entryHeight)
                .Color(e.IsBinary ? ColorRgba.Green : ColorRgba.Red);
              return new Mafi.Unity.Ui.Library.TableUi.CellRow(1) { label };
            })
          }
        }
      };
      return table;
    }

    private class ExprToken {
      public readonly (string Operator, bool IsBinary, Lyst<(OpCode OpCode, object Operand)> IL)? Operator = null;
      public readonly Fix32? Value = null;
      public readonly char? Argument = null;
      public byte? ArgIdx => (Argument is not null) ? GetParamIdx(Argument?.ToString()) : null;
      public ExprToken((string, bool, Lyst<(OpCode, object)>) op){ Operator = op; }
      public ExprToken(Fix32 val){ Value = val; }
      public ExprToken(char c) { Argument = c; }
      public override string ToString() {
        if (Operator is not null)  return $"Operator '{Operator.Value.Operator}'";
        if (Value is not null)     return $"Immediate value '{Value.Value}'";
        if (Argument is not null) return $"Argument '{Argument.Value}'";
        return "Invalid token!";
      }
      public static byte? GetParamIdx(string str) {
        if (str.Length != 1) return null;
        return str[0] switch {
          'X' => (byte?)0,
          'A' => (byte?)1,
          'B' => (byte?)2,
          'C' => (byte?)3,
          'D' => (byte?)4,
          'E' => (byte?)5,
          'F' => (byte?)6,
          'G' => (byte?)7,
          _ => null,
        };
      }
    }
  }
  ///<summary>A class that can be used for disassembly & assembly of IL sequences.</summary>
  internal class ILParser {
    ///<summary> A dictionary of all opcodes thats used by the IL disassembler.</summary>
    private static readonly Dictionary<short, OpCode> OpCodeMap = [];
    ///<summary> A special opcode that is used by this dis-/assembler for injecting and keeping track of labels.<br/>
    ///Please <b>DO NOT</b> use this for anything that's not related for this dis-/assembler,<br/>
    ///because it doesn't really exist and I have no idea just how or what would break,<br/>
    ///if this opcode was passed to a ILGenerator instance. <i>You've been warned!</i></summary>
    internal static readonly OpCode Label;
    static ILParser() {
      #if DEV_ONLY
      string str = "IL OpCode list:\n";
      #endif
      foreach (OpCode op in typeof(OpCodes).GetFields(BindingFlags.Static | BindingFlags.Public).Where(fI => fI.FieldType == typeof(OpCode)).Select(fI => (OpCode)fI.GetValue(null))) {
        OpCodeMap.Add(op.Value, op);
        #if DEV_ONLY
        #pragma warning disable CS0162
        if (Testing.LOG_IL_INIT) str += $"{op.Name,15} = 0x{op.Value:X4}\n";
        #pragma warning restore CS0162
        #endif
      }
      { // Create a dummy opcode "label"
        short i = OpCodeMap.Last().Key;
        while (OpCodeMap.ContainsKey(i)) { i++; }
        //Log.Info($"Next empty opcode id is 0x{i:X4}, that will become the dummy 'label'-s opcode's id ...");
        int p = ((i << 8) & 0xFF00) | ((i >> 8) & 0xFF);
        const int q = (9 << 24) | ((int)OperandType.InlineNone << 16) | (6 << 8) | 0;
        var names = (string[])typeof(OpCode).Module.GetTypes().Where(t => t.Name == "OpCodeNames").Single()
          .GetField("names", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        names[256 + ((byte)i)] = "label";
        Label = (OpCode)typeof(OpCode).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, typeof(int).Repeat(2), null).Invoke([p, q]);
        //Log.Info($"Checking if the dummy opcode is correct ...\nid: 0x{label.Value:X4}, type: {label.OpCodeType}, flow: {label.FlowControl}\nsize: {label.Size}, args: {label.OperandType}\npop: {label.StackBehaviourPop}, push: {label.StackBehaviourPush}");
        OpCodeMap.Add(Label.Value, Label);
        #if DEV_ONLY
        #pragma warning disable CS0162
        if (Testing.LOG_IL_INIT) str += $"{Label.Name,15} = 0x{Label.Value:X4}\n";
        #pragma warning restore CS0162
        #endif
      }
      #if DEV_ONLY
      #pragma warning disable CS0162
      if (Testing.LOG_IL_INIT) Log.Info(str);
      #pragma warning restore CS0162
      #endif
    }
    public readonly Lyst<(OpCode OpCode, object Operand)> IL = [];
    /// <summary>This will use the disassembler on the provided method and use it's IL sequence,<br/>
    /// and create a new ILParser instance with that IL sequence stored inside.</summary>
    /// <param name="methodBase">The method to disassemble.</param>
    public ILParser(MethodBase methodBase) {
      ctor_impl(methodBase);
    }
    /// <summary>This bypasses the disassembler and is directly setting it's IL sequence to the provided one with <b>NO</b> checks at all.<br/><i>Use with caution!</i></summary>
    /// <param name="IL">The sequence to initialize to.</param>
    internal ILParser(Lyst<(OpCode OpCode, object Operand)> IL) {
      this.IL = IL;
    }
    /// <summary>The implementation of the disassembler that's used for disassembling methods into IL sequences.</summary>
    /// <param name="methodBase">The method to disassemble.</param>
    private void ctor_impl(MethodBase methodBase) {
      byte[] rawIL = methodBase.GetMethodBody().GetILAsByteArray();
      Dict<int, string> branchMap = [];
      for (int i = 0; i < rawIL.Length;) {
        foreach (var br in branchMap) {
          if (br.Key == i) IL.Add((Label, br.Value));
        }
        OpCode op;
        try {
          short val = BitConverter.ToInt16(rawIL, i);
          val = (short)(((val << 8) & 0xFF00) | ((val >> 8) & 0xFF));
          op = OpCodeMap[val];
        } catch {
          op = OpCodeMap[rawIL[i]];
        }
        switch (op.OperandType) {
          case OperandType.InlineNone: {
            IL.Add((op, null));
            i += op.Size;
            break;
          }
          case OperandType.ShortInlineBrTarget:
          case OperandType.ShortInlineI:
          case OperandType.ShortInlineVar: {
            if ((op.FlowControl == FlowControl.Branch) || (op.FlowControl == FlowControl.Cond_Branch)) {
              int rel = rawIL[i + op.Size], trg = i + 2 + rel;
              if (branchMap.ContainsKey(trg)) {
                IL.Add((op, branchMap.Where(e => e.Key == trg).Single().Value));
              } else {
                string brName = $"{methodBase.ReflectedType.Name}.{methodBase.Name}:{branchMap.Count}";
                branchMap.Add(trg, brName);
                IL.Add((op, brName));
                if (rel < 0) {
                  int idx = IL.Count, j = 0;
                  while (j > trg) {
                    j -= IL[--idx].TotalInstructionLength();
                  }
                  IL.Insert(idx, (Label, brName));
                }
              }
            } else IL.Add((op, rawIL[i + op.Size]));
            i += op.Size + 1;
            break;
          }
          case OperandType.InlineVar: {
            IL.Add((op, BitConverter.ToInt16(rawIL, i + op.Size)));
            i += op.Size + 2;
            break;
          }
          default: {
            int value = BitConverter.ToInt32(rawIL, i + op.Size);
            if (op == OpCodes.Ldstr) {
              IL.Add((op, methodBase.Module.ResolveString(value)));
              goto finished_int_processing;
            }
            if (((OpCode[])[OpCodes.Call, OpCodes.Newobj]).Contains(op)) {
              var methBase = methodBase.Module.ResolveMethod(value);
              (methBase != null).AssertTrue("Method base is null!");
              IL.Add((op, methBase));
              goto finished_int_processing;
            }
            if (((OpCode[])[OpCodes.Ldfld, OpCodes.Ldsfld]).Contains(op)) {
              var fInfo = methodBase.Module.ResolveField(value);
              (fInfo != null).AssertTrue("Field info is null!");
              IL.Add((op, fInfo));
              goto finished_int_processing;
            }
            if (((OpCode[])[OpCodes.Box, OpCodes.Unbox, OpCodes.Ldobj, OpCodes.Initobj]).Contains(op)) {
              var tInfo = methodBase.Module.ResolveType(value).GetTypeInfo();
              (tInfo != null).AssertTrue("Type info is null!");
              IL.Add((op, tInfo));
              goto finished_int_processing;
            }
            if ((op.FlowControl == FlowControl.Branch) || (op.FlowControl == FlowControl.Cond_Branch)) {
              int rel = rawIL[i + op.Size], trg = i + 5 + rel;
              if (branchMap.ContainsKey(trg)) {
                IL.Add((op, branchMap.Where(e => e.Key == trg).Single().Value));
              } else {
                string brName = $"{methodBase.ReflectedType.Name}.{methodBase.Name}:{branchMap.Count}";
                branchMap.Add(trg, brName);
                IL.Add((op, brName));
                if (rel < 0) {
                  int idx = IL.Count, j = 0;
                  while (j > trg) {
                    j -= IL[--idx].TotalInstructionLength();
                  }
                  IL.Insert(idx, (Label, brName));
                }
              }
              goto finished_int_processing;
            }
            IL.Add((op, value));
            finished_int_processing:
            i += op.Size + 4;
            break;
          }
          case OperandType.InlineI8:
          case OperandType.InlineR: {
            IL.Add((op, BitConverter.ToInt64(rawIL, i + op.Size)));
            i += op.Size + 8;
            break;
          }
        }
      }
      #if DEV_ONLY
      if (Testing.LOG_IL_DASM)
        #pragma warning disable CS0162
        PrintILinLog($"Function '{methodBase.ReflectedType.Name}.{methodBase.Name}' disassembly:\n");
        #pragma warning restore CS0162
      #endif
    }
    /// <summary>A method that can be used to print the IL sequence in a way that resembles an IL assembler.</summary>
    /// <param name="header">The header string to append to the beginning of the Log output.</param>
    public bool PrintILinLog(string header = default) {
      var branchMap = new Dict<OpCode, OpCode>() {
          { OpCodes.Br_S, OpCodes.Br },
          { OpCodes.Brtrue_S, OpCodes.Brtrue },
          { OpCodes.Brfalse_S, OpCodes.Brfalse },
          { OpCodes.Beq_S, OpCodes.Beq },
          { OpCodes.Bge_S, OpCodes.Bge },
          { OpCodes.Bgt_S, OpCodes.Bgt },
          { OpCodes.Ble_S, OpCodes.Ble },
          { OpCodes.Blt_S, OpCodes.Blt },
          { OpCodes.Bne_Un_S, OpCodes.Bne_Un },
          { OpCodes.Bge_Un_S, OpCodes.Bge_Un },
          { OpCodes.Bgt_Un_S, OpCodes.Bgt_Un },
          { OpCodes.Ble_Un_S, OpCodes.Ble_Un },
          { OpCodes.Blt_Un_S, OpCodes.Blt_Un }
        };
      bool noWarning = true;
      int addr = 0; int idx = 0; int j = 0;
      var IL_E = ((IEnumerable<(OpCode OpCode, object Operand)>)IL).Select(instr => new { idx = j++, instr }).ToArray();
      foreach ((OpCode OpCode, object Operand) in IL) {
        int oprSize = OpCode.OperandSize();
        string oprStr = "";
        switch (Operand) {
          case null: break;
          case byte:
          case short:
          case int:
          case long:
            ulong intValue = ((ulong)(long)Convert.ChangeType(Operand, typeof(long))) & (ulong.MaxValue >> (64 - (oprSize << 3)));
            oprStr = string.Format($"0x{{0:X{oprSize << 1}}} {{0:D}}", intValue);
            break;
          case float value: oprStr = string.Format("{0:N}f", value); break;
          case double value: oprStr = string.Format("{0:N}", value); break;
          case string str: oprStr = $"\"{str}\""; break;
          case MethodInfo mInfo:
            oprStr = $"{mInfo.ReturnType} {mInfo.ReflectedType}.{mInfo.Name}({mInfo.GetParameters().Select(p => $"{p.ParameterType} {p.Name}").JoinStrings(", ")})";
            break;
          case ConstructorInfo cInfo:
            oprStr = $"{cInfo.ReflectedType}.{cInfo.Name}({cInfo.GetParameters().Select(p => $"{p.ParameterType} {p.Name}").JoinStrings(", ")})";
            break;
          case FieldInfo fInfo: oprStr = $"{fInfo.FieldType} {fInfo.DeclaringType.Name}.{fInfo.Name}"; break;
          case TypeInfo tInfo: oprStr = tInfo.FullName; break;
          default: oprStr = $"Unsupported type: '{Operand.GetType()}' '{Operand}'"; noWarning = false; break;
        }
        if ((OpCode.FlowControl == FlowControl.Branch) || (OpCode.FlowControl == FlowControl.Cond_Branch)) {
          string labelName = (string)Operand;
          var searchRes = IL_E.Where(e => (e.instr.OpCode == Label) && (e.instr.Operand.GetType() == typeof(string)) && ((string)e.instr.Operand == labelName));
          if (searchRes.Count() == 1) {
            int rel = 0, trg = searchRes.First().idx, startAddr = addr + OpCode.Size + oprSize; j = idx;
            try {
              if (trg >= idx) while (j < trg) {
                rel += IL[++j].TotalInstructionLength();
              }
              else while (j > trg) {
                rel -= IL[--j].TotalInstructionLength();
              }
              oprStr = $"'{labelName}' (0x{rel:X4}, {rel:D4}) => ({trg:D4} / {trg + 1:D4}, IL_{rel + startAddr:X4})";
              /*if ((rel > sbyte.MinValue) && (rel < sbyte.MaxValue)) {
                IL[idx] = (branchMap.Where(e => (e.Key == OpCode) || (e.Value == OpCode)).First().Key, labelName);
              } else {
                IL[idx] = (branchMap.Where(e => (e.Key == OpCode) || (e.Value == OpCode)).First().Value, labelName);
              }*/
            } catch {
              noWarning = false;
              oprStr = $"'{labelName}' 'Branch target alignment error!' (0x{rel:X4}, {rel:D4}) => ({trg:D4} / {trg + 1:D4}, IL_{rel + startAddr:X4})";
            }
          } else {
            noWarning = false; oprStr = $"'{labelName}' => 'Branch target alignment error!'";
          }
        }
        if (OpCode == Label) {
          oprStr = $"'{(string)Operand}'";
        }
        header += $"{idx:D4}, IL_{addr:X4}: {/*IL[idx].*/OpCode.Name,15} {oprStr}\n";
        addr += /*IL[idx].TotalInstructionLength()*/OpCode.Size + oprSize; idx++;
      }
      Log.Info(header);
      return noWarning;
    }
    /// <summary>The method that can be used to assemble the stored IL sequence into an easily invocable method.</summary>
    /// <param name="returnType">The type of the return type of to-be created method.</param>
    /// <param name="parameterTypes">The types of the arguments of the to-be created method.</param>
    public DynamicMethod MakeDynamicMethod(Type returnType, Type[] parameterTypes) {
      var dMeth = new DynamicMethod("CompiledProgrammableNetworkExpression", returnType, parameterTypes);
      var gen = dMeth.GetILGenerator();
      Dict<string, Label> labels = [];
      Lyst<Type> stackTypes = [];
      Dict<uint, Type> localTypes = [];
      (OpCode OpCode, object Operand) wide = default; int idx = default;
      try {
        for (idx = 0; idx < IL.Count; idx++) {
          var entry = IL[idx];
          if (entry.OpCode == Label) {
            string labelName = (string)entry.Operand;
            if (!labels.ContainsKey(labelName)) {
              labels.Add(labelName, gen.DefineLabel());
            }
            gen.MarkLabel(labels[labelName]);
            continue;
          }
          { // Local variable handler
            wide = entry.WidenLocAndArgInstructions();
            switch (wide.OpCode) {
              case OpCode op when op == OpCodes.Stloc: {
                bool cond = !localTypes.ContainsKey((uint)(short)wide.Operand);
                Type type = stackTypes.PopLast();
                //Log.Info($"Found a store local {(short)wide.Operand} instruction, which tries to store a {type}. Will it be added to the list of locals: {cond}");
                if (cond) localTypes.Add((uint)(short)wide.Operand, type);
                break;
              }
              case OpCode op when op == OpCodes.Initobj: {
                var prev = IL[idx-1].WidenLocAndArgInstructions();
                if (IL[idx-1].WidenLocAndArgInstructions().OpCode == OpCodes.Ldloca) {
                  Type type = (Type)wide.Operand;
                  //Log.Info($"Found a local variable {(short)prev.Operand} initialization instruction, which tries to initialize a {type}. Adding it to the list of locals ...");
                  localTypes.Add((uint)(short)prev.Operand, type);
                }
                break;
              }
              case OpCode op when op == OpCodes.Ldloc: {
                stackTypes.Add(localTypes[(uint)(short)wide.Operand]);
                break;
              }
              case OpCode op when op == OpCodes.Ldarg: {
                stackTypes.Add(parameterTypes[(uint)(short)wide.Operand]);
                break;
              }
              case OpCode op when new OpCode[]{
                  OpCodes.Conv_I, OpCodes.Conv_I1,
                  OpCodes.Conv_I2, OpCodes.Conv_I4
                }.Contains(op): {
                stackTypes.Last = typeof(int);
                break;
              }
              case OpCode op when op == OpCodes.Conv_I8: {
                stackTypes.Last = typeof(long);
                break;
              }
              case OpCode op when (op == OpCodes.Conv_R4) || (op == OpCodes.Conv_R_Un): {
                stackTypes.Last = typeof(float);
                break;
              }
              case OpCode op when op == OpCodes.Conv_R8: {
                stackTypes.Last = typeof(double);
                break;
              }
              default: {
                var pop = wide.GetILInstructionPopCount();
                Type lastType = stackTypes.LastMaybe().ValueOrNull;
                for (int i = 0; i < pop; i++) lastType = stackTypes.PopLast();
                switch (wide.OpCode.StackBehaviourPush) {
                  case StackBehaviour.Push0: break;
                  case StackBehaviour.Push1: { switch(entry.Operand) {
                    case FieldInfo fInfo: stackTypes.Add(fInfo.FieldType); break;
                    default: stackTypes.Add(lastType); break;
                    } break;
                  }
                  case StackBehaviour.Push1_push1: stackTypes.AddRange(new Type[]{ lastType, lastType }); break;
                  case StackBehaviour.Pushi: stackTypes.Add(typeof(int)); break;
                  case StackBehaviour.Pushi8: stackTypes.Add(typeof(long)); break;
                  case StackBehaviour.Pushr4: stackTypes.Add(typeof(float)); break;
                  case StackBehaviour.Pushr8: stackTypes.Add(typeof(double)); break;
                  case StackBehaviour.Pushref: { switch (entry.Operand) {
                    case string str:     stackTypes.Add(typeof(string)); break;
                    case TypeInfo tInfo: stackTypes.Add(tInfo); break;
                    default: throw new Exception("TODO: handle assembling of pushing references for more types instruction of operands!");
                    } break;
                  }
                  case StackBehaviour.Varpush: { switch (entry.Operand) {
                    case MethodInfo mInfo:      stackTypes.Add(mInfo.ReturnType); break;
                    case ConstructorInfo cInfo: stackTypes.Add(cInfo.DeclaringType); break;
                    default: throw new Exception("TODO: handle assembling of pushing variables for more types instruction of operands!");
                    } break;
                  }
                  default: throw new Exception("Error, unknown push behaviour!");
                }
                break;
              }
            }
          }
          if (entry.OpCode.FlowControl == FlowControl.Branch || entry.OpCode.FlowControl == FlowControl.Cond_Branch) {
            string labelName = (string)entry.Operand;
            if (!labels.ContainsKey(labelName)) {
              labels.Add(labelName, gen.DefineLabel());
            }
            gen.Emit(entry.OpCode, labels[labelName]);
            continue;
          }
          switch (entry.Operand) {
            case null:                  gen.Emit(entry.OpCode); break;
            case byte value:            gen.Emit(entry.OpCode, value); break;
            case short value:           gen.Emit(entry.OpCode, value); break;
            case int value:             gen.Emit(entry.OpCode, value); break;
            case long value:            gen.Emit(entry.OpCode, value); break;
            case float value:           gen.Emit(entry.OpCode, value); break;
            case double value:          gen.Emit(entry.OpCode, value); break;
            case string str:            gen.Emit(entry.OpCode, str); break;
            case MethodInfo mInfo:      gen.Emit(entry.OpCode, mInfo); break;
            case ConstructorInfo cInfo: gen.Emit(entry.OpCode, cInfo); break;
            case FieldInfo fInfo:       gen.Emit(entry.OpCode, fInfo); break;
            case TypeInfo tInfo:        gen.Emit(entry.OpCode, tInfo); break;
            default: Log.Error($"Found operand parameter of unsupported type: '{entry.Operand.GetType()}' !"); break;
          }
        }
        //if (localTypes.Count != 0) Log.Info($"Defining {localTypes.Count} locals of type 'int' ...");
        uint localCount = localTypes.IsEmpty() ? 0 : localTypes.Keys.Max() + 1;
        for (uint i = 0; i < localCount; i++) {
          LocalBuilder local;
          if (!localTypes.ContainsKey(i)) { local = gen.DeclareLocal(typeof(int)); Log.Info($"There was no entry for local 'num{i}'!"); }
          else { local = gen.DeclareLocal(localTypes.Get(i).ValueOrNull ?? typeof(int)); Log.Info($"Defining local 'num{i}' as '{localTypes.Get(i).ValueOrNull ?? typeof(int)}'"); }
          local.SetLocalSymInfo($"num{i}", (int)i, (int)i + 1);
        }
      } catch {
        PrintILinLog($"Printing the contents of the IL code that's failing to assemble (potentially during the processing of a {wide.OpCode.Name} instruction @ index {idx:D4}):\n");
        throw;
      }
      return dMeth;
    }
  }
  internal static class ILExtensions {
    /// <summary>A method that obtains the size in bytes of the operand expected for the provided opcode.</summary>
    /// <param name="op">The opcode to check.</param>
    public static int OperandSize(this OpCode op) {
      switch (op.OperandType) {
        case OperandType.InlineNone: {
          return 0;
        }
        case OperandType.ShortInlineBrTarget:
        case OperandType.ShortInlineI:
        case OperandType.ShortInlineVar: {
          return 1;
        }
        case OperandType.InlineVar: {
          return 2;
        }
        default: {
          return 4;
        }
        case OperandType.InlineI8:
        case OperandType.InlineR: {
          return 8;
        }
      }
    }
    /// <summary>A method that obtains the total size in bytes of the whole provided instruction from the provided opcode.</summary>
    /// <param name="instr">The instruction to check.</param>
    public static int TotalInstructionLength(this(OpCode OpCode, object Operand) instr) {
      return instr.OpCode.Size + instr.OpCode.OperandSize();
    }
    /// <summary>A method that alters any local or argument variable access instructions to use the widest forms available.<br></br>
    /// This simplifies the handling of these instructions, since the local / argument index,<br/>
    /// get's put into the Operand of these instructions as an int. </summary>
    /// <param name="instr">The instruction to alter.</param>
    public static (OpCode OpCode, object Operand) WidenLocAndArgInstructions(this(OpCode OpCode, object Operand) instr) {
      return instr.OpCode switch {
        var op when op == OpCodes.Ldarg_0 => (OpCodes.Ldarg, (short)0),
        var op when op == OpCodes.Ldarg_1 => (OpCodes.Ldarg, (short)1),
        var op when op == OpCodes.Ldarg_2 => (OpCodes.Ldarg, (short)2),
        var op when op == OpCodes.Ldarg_3 => (OpCodes.Ldarg, (short)3),
        var op when op == OpCodes.Ldloc_0 => (OpCodes.Ldloc, (short)0),
        var op when op == OpCodes.Ldloc_1 => (OpCodes.Ldloc, (short)1),
        var op when op == OpCodes.Ldloc_2 => (OpCodes.Ldloc, (short)2),
        var op when op == OpCodes.Ldloc_3 => (OpCodes.Ldloc, (short)3),
        var op when op == OpCodes.Stloc_0 => (OpCodes.Stloc, (short)0),
        var op when op == OpCodes.Stloc_1 => (OpCodes.Stloc, (short)1),
        var op when op == OpCodes.Stloc_2 => (OpCodes.Stloc, (short)2),
        var op when op == OpCodes.Stloc_3 => (OpCodes.Stloc, (short)3),
        var op when op == OpCodes.Ldarg_S => (OpCodes.Ldarg, (short)(byte)instr.Operand),
        var op when op == OpCodes.Starg_S => (OpCodes.Starg, (short)(byte)instr.Operand),
        var op when op == OpCodes.Ldloc_S => (OpCodes.Ldloc, (short)(byte)instr.Operand),
        var op when op == OpCodes.Stloc_S => (OpCodes.Stloc, (short)(byte)instr.Operand),
        var op when op == OpCodes.Ldloca_S => (OpCodes.Ldloca, (short)(byte)instr.Operand),
        _ => instr
      };
    }
    /// <summary>A method that alters any local or argument variable access instructions to output or use,<br/>
    /// an address to a variable and instead just gives the variable value.</summary>
    /// <param name="instr">The instruction to alter.</param>
    public static (OpCode OpCode, object Operand) UnAddrInstr(this(OpCode OpCode, object Operand) instr) {
      return instr.OpCode switch {
        var op when op == OpCodes.Ldarga => (OpCodes.Ldarg, instr.Operand),
        var op when op == OpCodes.Ldflda => (OpCodes.Ldfld, instr.Operand),
        var op when op == OpCodes.Ldloca => (OpCodes.Ldloc, instr.Operand),
        var op when op == OpCodes.Ldarga_S => (OpCodes.Ldarg_S, instr.Operand),
        var op when op == OpCodes.Ldloca_S => (OpCodes.Ldloc_S, instr.Operand),
        _ => instr
      };
    }
    /// <summary>A method that obtains the count of how many elements should get popped<br/>
    /// from the stack for the provided instruction (according to the provided opcode).</summary>
    /// <param name="instr">The instruction to check.</param>
    public static int GetILInstructionPopCount(this(OpCode OpCode, object Operand) instr) {
      return instr.OpCode.StackBehaviourPop switch {
        StackBehaviour.Pop0 => 0,
        StackBehaviour.Pop1 => 1,
        StackBehaviour.Pop1_pop1 => 2,
        StackBehaviour.Popi => 1,
        StackBehaviour.Popi_pop1 => 2,
        StackBehaviour.Popi_popi => 2,
        StackBehaviour.Popi_popi8 => 2,
        StackBehaviour.Popi_popi_popi => 3,
        StackBehaviour.Popi_popr4 => 2,
        StackBehaviour.Popi_popr8 => 2,
        StackBehaviour.Popref => 1,
        StackBehaviour.Popref_pop1 => 2,
        StackBehaviour.Popref_popi => 2,
        StackBehaviour.Popref_popi_pop1 => 3,
        StackBehaviour.Popref_popi_popi => 3,
        StackBehaviour.Popref_popi_popi8 => 3,
        StackBehaviour.Popref_popi_popr4 => 3,
        StackBehaviour.Popref_popi_popr8 => 3,
        StackBehaviour.Popref_popi_popref => 3,
        StackBehaviour.Varpop => instr.Operand switch {
          MethodBase mBase => mBase.GetParameters().Length,
          _ => instr.OpCode == OpCodes.Ret ? 1 : throw new Exception("TODO: handle assembling of popping variables for more types instruction of operands!")
        },
        _ => throw new Exception($"Unhandled type of pop stack behaviour: {instr.OpCode.StackBehaviourPop}")
      };
    }
    /// <summary>A method that obtains the count of how many elements should get pushed<br/>
    /// to the stack due to the provided instruction (according to the provided opcode).</summary>
    /// <param name="instr">The instruction to check.</param>
    public static int GetILInstructionPushCount(this(OpCode OpCode, object Operand) instr) {
      return instr.OpCode.StackBehaviourPush switch {
        StackBehaviour.Push0 => 0,
        StackBehaviour.Push1 => 1,
        StackBehaviour.Push1_push1 => 2,
        StackBehaviour.Pushi => 1,
        StackBehaviour.Pushi8 => 1,
        StackBehaviour.Pushr4 => 1,
        StackBehaviour.Pushr8 => 1,
        StackBehaviour.Pushref => 1,
        StackBehaviour.Varpush => instr.Operand switch {
          MethodBase mBase => mBase.GetParameters().Length,
          _ => throw new Exception("TODO: handle assembling of pushing variables for more types instruction of operands!")
        },
        _ => throw new Exception($"Unhandled type of push stack behaviour: {instr.OpCode.StackBehaviourPush}")
      };
    }
    /*internal static byte[] GetRawIL(this ILGenerator gen) {
      return [.. ((byte[])typeof(ILGenerator).GetField("code", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(gen)).Take((int)typeof(ILGenerator).GetField("code_len", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(gen))];
    }*/
    /// <summary>A method that inserts a range of elements at the given index.</summary>
    /// <param name="list">The list to insert the new values into.</param>
    /// <param name="idx">Index to insert the range of new elements at.</param>
    /// <param name="values">The values to be inserted.</param>
    internal static void InsertRange<T>(this Lyst<T> list, int idx, IEnumerable<T> values) {
      int lim = values.Count();
      for (int i = 0; i < lim; i++) {
        list.Insert(i + idx, values.ElementAt(i));
      }
    }
    /// <summary>A method that sets an element in a dict or adds an element into it if not already present.</summary>
    /// <param name="dict">The dict to set / add the new value in/-to.</param>
    /// <param name="key">The key to set / add the new value at.</param>
    /// <param name="value">The value to be set / added to the dict.</param>
    public static void SetOrAddIfMissing<K,V>(this Dict<K,V> dict, K key, V value) {
      if (dict.ContainsKey(key)) {
        dict[key] = value;
        return;
      } else {
        dict.Add(key, value);
        return;
      }
    }
  }
}