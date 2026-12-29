using System.Windows;

namespace Dreamine.UI.Wpf.Controls.MessageBox
{
	/// <summary>
	/// \if KO
	/// <para>자동 클릭과 버튼 활성화 지연을 지원하는 사용자 지정 메시지 상자를 동기 또는 비동기로 표시합니다.</para>
	/// \endif
	/// \if EN
	/// <para>Displays custom message boxes synchronously or asynchronously with optional auto-click and button-enable delays.</para>
	/// \endif
	/// </summary>
	public static class DreamineMessageBox
	{
		// Several different dialogs can be queued or running in nested dispatcher frames.
		private static readonly HashSet<(string Title, string Message, MessageBoxImage Icon, MessageBoxButton Buttons)> Pending = new();

		/// <summary>
		/// \if KO
		/// <para>메시지 상자의 소유자로 사용할 현재 활성 WPF 창을 찾습니다.</para>
		/// \endif
		/// \if EN
		/// <para>Finds the currently active WPF window to use as the message-box owner.</para>
		/// \endif
		/// </summary>
		/// <returns>
		/// \if KO
		/// <para>활성 창이며 없으면 null입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The active window, or null when none is active.</para>
		/// \endif
		/// </returns>
		/// <exception cref="NullReferenceException">
		/// \if KO
		/// <para>WPF <see cref="Application.Current"/>가 없으면 발생합니다.</para>
		/// \endif
		/// \if EN
		/// <para>Thrown when there is no current WPF <see cref="Application"/>.</para>
		/// \endif
		/// </exception>
		private static Window? GetActiveWindow()
		{
			return Application.Current.Windows
				.OfType<Window>()
				.FirstOrDefault(w => w.IsActive);
		}

		/// <summary>
		/// \if KO
		/// <para>UI Dispatcher에서 사용자 지정 메시지 상자를 모달 방식으로 표시하고 결과를 반환합니다.</para>
		/// \endif
		/// \if EN
		/// <para>Displays a custom message box modally on the UI dispatcher and returns its result.</para>
		/// \endif
		/// </summary>
		/// <param name="message">
		/// \if KO
		/// <para>표시할 메시지입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The message to display.</para>
		/// \endif
		/// </param>
		/// <param name="title">
		/// \if KO
		/// <para>창 제목입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The window title.</para>
		/// \endif
		/// </param>
		/// <param name="buttons">
		/// \if KO
		/// <para>표시할 버튼 구성입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The button configuration to display.</para>
		/// \endif
		/// </param>
		/// <param name="icon">
		/// \if KO
		/// <para>표시할 아이콘입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The icon to display.</para>
		/// \endif
		/// </param>
		/// <param name="autoClick">
		/// \if KO
		/// <para>지연 후 자동 선택할 결과입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The result selected automatically after the delay.</para>
		/// \endif
		/// </param>
		/// <param name="autoClickDelaySeconds">
		/// \if KO
		/// <para>자동 클릭까지의 초이며 0은 비활성화입니다.</para>
		/// \endif
		/// \if EN
		/// <para>Seconds before auto-click; zero disables it.</para>
		/// \endif
		/// </param>
		/// <param name="enableDelaySeconds">
		/// \if KO
		/// <para>버튼 활성화까지의 초이며 0은 지연 없음입니다.</para>
		/// \endif
		/// \if EN
		/// <para>Seconds before buttons are enabled; zero means no delay.</para>
		/// \endif
		/// </param>
		/// <returns>
		/// \if KO
		/// <para>사용자가 선택했거나 자동 클릭된 결과입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The user-selected or automatically selected result.</para>
		/// \endif
		/// </returns>
		/// <exception cref="NullReferenceException">
		/// \if KO
		/// <para>현재 WPF 애플리케이션이 없으면 발생합니다.</para>
		/// \endif
		/// \if EN
		/// <para>Thrown when there is no current WPF application.</para>
		/// \endif
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// \if KO
		/// <para>Dispatcher가 종료되었거나 창을 모달로 표시할 수 없으면 발생할 수 있습니다.</para>
		/// \endif
		/// \if EN
		/// <para>May be thrown when the dispatcher is shut down or the window cannot be shown modally.</para>
		/// \endif
		/// </exception>
		public static MessageBoxResult Show(
			string message,
			string title = "Information",
			MessageBoxButton buttons = MessageBoxButton.OK,
			MessageBoxImage icon = MessageBoxImage.None,
			MessageBoxResult autoClick = MessageBoxResult.None, int autoClickDelaySeconds = 0, int enableDelaySeconds = 0)
		{
			return Application.Current.Dispatcher.Invoke(() =>
			{
				var msgBox = new DreamineMessageBoxWindow(title, message, icon, buttons, autoClick, autoClickDelaySeconds, enableDelaySeconds)
				{
					Owner = GetActiveWindow()
				};
				msgBox.ShowDialog();
				return msgBox.Result;
			});
		}

		/// <summary>
		/// \if KO
		/// <para>같은 내용의 중복을 억제하며 사용자 지정 메시지 상자를 Dispatcher에 비동기로 예약합니다.</para>
		/// \endif
		/// \if EN
		/// <para>Asynchronously schedules a custom message box on the dispatcher while suppressing duplicates with identical content.</para>
		/// \endif
		/// </summary>
		/// <param name="message">
		/// \if KO
		/// <para>표시할 메시지입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The message to display.</para>
		/// \endif
		/// </param>
		/// <param name="title">
		/// \if KO
		/// <para>창 제목입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The window title.</para>
		/// \endif
		/// </param>
		/// <param name="buttons">
		/// \if KO
		/// <para>표시할 버튼 구성입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The button configuration to display.</para>
		/// \endif
		/// </param>
		/// <param name="icon">
		/// \if KO
		/// <para>표시할 아이콘입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The icon to display.</para>
		/// \endif
		/// </param>
		/// <param name="callback">
		/// \if KO
		/// <para>창이 닫힌 뒤 결과와 함께 호출할 선택적 콜백입니다.</para>
		/// \endif
		/// \if EN
		/// <para>An optional callback invoked with the result after the window closes.</para>
		/// \endif
		/// </param>
		/// <param name="autoClick">
		/// \if KO
		/// <para>지연 후 자동 선택할 결과입니다.</para>
		/// \endif
		/// \if EN
		/// <para>The result selected automatically after the delay.</para>
		/// \endif
		/// </param>
		/// <param name="autoClickDelaySeconds">
		/// \if KO
		/// <para>자동 클릭까지의 초입니다.</para>
		/// \endif
		/// \if EN
		/// <para>Seconds before auto-click.</para>
		/// \endif
		/// </param>
		/// <param name="enableDelaySeconds">
		/// \if KO
		/// <para>버튼 활성화까지의 초입니다.</para>
		/// \endif
		/// \if EN
		/// <para>Seconds before buttons are enabled.</para>
		/// \endif
		/// </param>
		/// <exception cref="NullReferenceException">
		/// \if KO
		/// <para>현재 WPF 애플리케이션이 없으면 호출 시 발생합니다.</para>
		/// \endif
		/// \if EN
		/// <para>Thrown at invocation when there is no current WPF application.</para>
		/// \endif
		/// </exception>
		/// <remarks>
		/// \if KO
		/// <para>Dispatcher 콜백 안에서 발생한 창 또는 사용자 콜백 예외는 호출자에게 동기적으로 전달되지 않습니다.</para>
		/// \endif
		/// \if EN
		/// <para>Window or user-callback exceptions raised inside the dispatcher callback are not delivered synchronously to the caller.</para>
		/// \endif
		/// </remarks>
		public static void ShowAsync(string message, string title = "Information",
			MessageBoxButton buttons = MessageBoxButton.OK,
			MessageBoxImage icon = MessageBoxImage.None,
			Action<MessageBoxResult>? callback = null,
			MessageBoxResult autoClick = MessageBoxResult.None, int autoClickDelaySeconds = 0, int enableDelaySeconds = 0)
		{
			var dispatcher = Application.Current.Dispatcher;
			var request = (title, message, icon, buttons);
			lock (Pending)
			{
				if (!Pending.Add(request))
					return;
			}

			bool released = false;
			void Release()
			{
				lock (Pending)
				{
					// Abort notification and the status check can observe the same cancellation.
					if (released)
						return;
					released = true;
					Pending.Remove(request);
				}
			}

			try
			{
				var operation = dispatcher.BeginInvoke(() =>
				{
					try
					{
						var result = Show(message, title, buttons, icon, autoClick, autoClickDelaySeconds, enableDelaySeconds);
						callback?.Invoke(result);
					}
					finally
					{
						Release();
					}
				});
				operation.Aborted += (_, _) => Release();
				if (operation.Status == System.Windows.Threading.DispatcherOperationStatus.Aborted)
					Release();
			}
			catch
			{
				Release();
				throw;
			}
		}
	}
}
