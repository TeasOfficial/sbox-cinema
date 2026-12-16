/// <summary>
/// Small pure-C# UI builder helpers for semantic class-based Sandbox.UI panels.
/// Ensures dynamic user strings never get tokenized or interpreted as rich text.
/// </summary>
public static class CinemaUi
{
	public static Panel Box( Panel parent, string classes = null )
	{
		var panel = new Panel();
		if ( !string.IsNullOrWhiteSpace( classes ) )
			panel.AddClass( classes );

		parent?.AddChild( panel );
		return panel;
	}

	public static Label Label( Panel parent, string text, string classes = null )
	{
		var label = new Label
		{
			Tokenize = false,
			IsRich = false,
			Text = text ?? ""
		};

		if ( !string.IsNullOrWhiteSpace( classes ) )
			label.AddClass( classes );

		parent?.AddChild( label );
		return label;
	}

	public static Button Button( Panel parent, string text, string classes, Action onClick )
	{
		var button = new Button
		{
			Text = text ?? ""
		};

		if ( !string.IsNullOrWhiteSpace( classes ) )
			button.AddClass( classes );

		if ( onClick is not null )
			button.AddEventListener( "onclick", onClick );

		parent?.AddChild( button );
		return button;
	}
}
