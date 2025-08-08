using System;
using Mafi;
using Mafi.Localization;
using Mafi.Unity.Ui;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.UiToolkit;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;
using ProgramableNetwork.Data.Mod.ExpressionEvaluation;

namespace ProgramableNetwork.Ui {
  public class ExpressionField : IField {
    internal static Window helpWindow;
    static ExpressionField() {
      helpWindow = new Window("Expressions documentation".AsLoc());
      helpWindow.MakeMovable();

      var contentPanel = new Panel {
        new Title("".AsLoc()),
        new Row() {
          (r) => r.AlignItemsStretch(),
          new Column(1) {
            (c) => c.AlignItemsStretch().PaddingLeft(10).PaddingRight(2),
            new Column(3) {
              (c) => c.Background(new ColorRgba(2237484)).MarginLeftRight(3).MarginBottom(6),
              new Label("Expressions".AsLoc()).FontBold().FontSize(16).AlignSelfCenter().MarginTop(2),
              new Label("Expression modules (such as <b>EXPR2</b>) allow one to use expressions, which are written in <b><color=#F8C769>RPN</color></b>, to compute complex equations, without the use of many modules to do so.".AsLoc()).TextLeftTop(),
            },
            new Column(3) {
              (c) => c.Background(new ColorRgba(2237484)).MarginLeftRight(3).MarginBottom(6),
              new Label("What is <color=#F8C769>RPN</color>?".AsLoc()).FontBold().FontSize(16).AlignSelfCenter().MarginTop(2),
              new Label("RPN is short for 'Reverse Polish Notation' otherwise known as 'suffix' notation, which is where instead of writing operators in-between operands (like one does when writing in the 'infix' notation, the most common way to write expressions), you put them after them.\nFor example the following expression written in the 'infix' notation\n<color=#F8C769>1 - 2</color>, is written in RPN like so: <color=#F8C769>1 2 -</color>, or <color=#F8C769>4 * (2 - 5)</color> in RPN is <color=#F8C769>4 2 5 - *</color>. For a more complete explanation one can use the internet to do further research on this topic.\n\nAs for why this notation was picked over the significantly more common one?\nIt's because it's simpler to parse, you can express every equation without using parentheses & it very closely maps to how the <color=#F8C769>MSIL</color>/<color=#F8C769>CIL</color>/<color=#F8C769>IL</color> (the language that <color=#F8C769>C#</color> compiles into) functions, which these expressions get compiled into <color=#F8C769>directly</color>.".AsLoc()).TextLeftTop(),
            },
            new Column(3) {
              (c) => c.Background(new ColorRgba(2237484)).MarginLeftRight(3),
              new Label("What is <color=#F8C769>Complexity</color>?".AsLoc()).FontBold().FontSize(16).AlignSelfCenter().MarginTop(2),
              new Label("As you can see in the operator table & the edit <color=#F8C769>expression</color>/<color=#F8C769>function</color> field UI, something called complexity is being listed. Basically, every operator has an associated complexity, which then get's summed together from all of the operators in an expression & then that value is being saved as the complexity of the given <color=#F8C769>expression</color>/<color=#F8C769>function</color>.\n\nWhile currently it has no effect on anything, but it one day be used to either restrict one from making/using too complex <color=#F8C769>expression</color>/<color=#F8C769>function</color> or it might cause extra power, maintenance and/or computing consumption.\n\nThe exact complexity values of every operators are subject to change & they get re-computed on the beginning of <b><color=#F8C769>every</color></b> gameplay session (along with the re-compilation of every expression).".AsLoc()).TextLeftTop(),
            },
          }.Width(450),
          new Column() {
            (c) => c.AlignItemsStretch().Background(new ColorRgba(2237484)),
            Expression.CreateOperatorTable().Width(250)
            }
          }
      };
      contentPanel.Size(700, 750);

      helpWindow.Body.Add(contentPanel);
    }
    public string Id { get; }
    public string Name { get; }
    public string ShortDesc { get; }
    public string Default { get; }
    public uint ArgCount { get; }
    public ExpressionField(string id, string name, string shortDesc, string defaultValue, uint argCount)
    {
      Id = id;
      Name = name;
      ShortDesc = shortDesc;
      Default = defaultValue;
      ArgCount = argCount;
    }

    public int Size => 80;

    public void Init(ControllerInspector inspector, Window parentWindow, UiComponent fieldContainer, UiContext uiContext, Module module, Action updateDialog)
    {
      RowContainer rootRow = fieldContainer.Row(this, module, out _);
      var rootColumn = new Column();
      var errorRow = new Row();
      var infoRow = new Row();
      var exprRow = new Row();
      rootColumn.Add(errorRow);
      rootColumn.Add(infoRow);
      rootColumn.Add(exprRow);
      rootRow.Add(rootColumn);

      var errorLabel = new Label();
      errorLabel.Color(ColorRgba.Red);
      errorLabel.Value(new LocStrFormatted(""));
      errorLabel.Width(200);
      errorLabel.Height(Sizes.BLOCK_SIZE * 2f);
      errorRow.Add(errorLabel);

      var complexityLabel = new Label();
      complexityLabel.Width(200 - Sizes.BLOCK_SIZE * 1.5f);
      complexityLabel.Height(Sizes.BLOCK_SIZE);
      infoRow.Add(complexityLabel);

      var helpButton = new ButtonIcon(Mafi.Unity.Assets.Unity.UserInterface.General.Info128_png);
      helpButton.IconSize(Sizes.IMAGE_SIZE, Sizes.IMAGE_SIZE);
      helpButton.Width(Sizes.BLOCK_SIZE * 1.5f);
      helpButton.Height(Sizes.BLOCK_SIZE);
      infoRow.Add(helpButton);

      helpButton.OnClick(() => {
        if (helpWindow.IsOpen) helpWindow.BringToFront();
        else helpWindow.Open(uiContext.UiRoot);
      });

      parentWindow.OnCloseStart += (w) => {
        helpWindow.Close();
      };

      var expressionEditor = new TextField();
      expressionEditor.Value(new LocStrFormatted(module.Field[Id, false]));
      expressionEditor.Width(200 - Sizes.BLOCK_SIZE * 1.5f);
      expressionEditor.Height(Sizes.BLOCK_SIZE);
      exprRow.Add(expressionEditor);

      var setButton = new ButtonIcon(Mafi.Unity.Assets.Unity.UserInterface.General.Save_svg);
      setButton.IconSize(Sizes.IMAGE_SIZE, Sizes.IMAGE_SIZE);
      setButton.Width(Sizes.BLOCK_SIZE * 1.5f);
      setButton.Height(Sizes.BLOCK_SIZE);
      setButton.Enabled(false);
      exprRow.Add(setButton);

      Expression expr = module.Field.Expression(Id);
      complexityLabel.Value(new LocStrFormatted($"Complexity: {((expr?.IsValid ?? false) ? expr.Complexity.ToString() : "err")}"));

      expressionEditor.OnValueChanged((str) => {
        try {
          expr = Expression.CreateExpression(str, ArgCount);
          complexityLabel.Value(new LocStrFormatted($"Complexity: {expr.Complexity}"));
          errorLabel.Value(LocStrFormatted.Empty);
          setButton.Enabled(true);
        } catch(Exception ex) {
          setButton.Enabled(false);
          errorLabel.Value(new LocStrFormatted(ex.ToString()));
        }
      });

      setButton.OnClick(() => {
        module.Field[Id, false] = expressionEditor.GetText();
        module.Expressions.SetOrAddIfMissing("field__" + Id, expr);
        setButton.Enabled(false);
      });

    }

    public void Validate(Module module)
    {
      // nothing to do
    }

    public void InitData(Module module)
    {
      module.Field[Id, false] = Default;
    }
  }
}