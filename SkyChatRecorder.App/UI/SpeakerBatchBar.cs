using SkyChatRecorder.Core.Models;

namespace SkyChatRecorder.UI;

/// <summary>Filtering is a workbench-only projection; batch edits are anchored to selected entry IDs.</summary>
public sealed class SpeakerBatchBar : Border
{
    private sealed record FilterItem(SpeakerChoice? Choice)
    {
        public override string ToString()=>Choice?.Label??"全部发言方";
    }
    private readonly AppController c;
    private readonly TimelineList timeline;
    private readonly ComboBox filter=new(){Name="SpeakerFilterPicker",MinWidth=124,MaxWidth=185,FontSize=11.5};
    private readonly ComboBox target=new(){Name="BatchSpeakerTargetPicker",MinWidth=100,MaxWidth=160,FontSize=11.5};
    private readonly CheckBox folded=new(){Name="SpeakerFilterIncludeFolded",Content="含折叠原文",FontSize=11.5,VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock counts=new(){Name="SpeakerBatchCount",FontSize=11.5,VerticalAlignment=VerticalAlignment.Center};
    private readonly Button selectAll,clearSelection,apply,manage;
    private IReadOnlyList<SpeakerChoice> known=Array.Empty<SpeakerChoice>();
    private string? sessionId;
    private bool synchronizing,busy;

    public SpeakerBatchBar(AppController controller,TimelineList timeline)
    {
        c=controller;this.timeline=timeline;
        Name="SpeakerBatchBar";
        BorderThickness=new Thickness(0,0,0,1);Padding=new Thickness(16,7,16,7);
        this.BindBg("BgRail").BindBorder("BorderSubtle");
        var stack=new StackPanel();
        Child=stack;
        var first=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=UiHelpers.Text("发言人筛选",11.5,"InkSecondary",FontWeights.SemiBold);
        title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(0,0,8,4);
        first.Children.Add(title);
        filter.Margin=new Thickness(0,0,8,4);
        filter.ToolTip="按发言方筛选当前会话的记录；未标注仅匹配已完成、尚未标注的记录。";
        first.Children.Add(filter);
        folded.Margin=new Thickness(0,0,8,4);
        folded.ToolTip="显示疑似重复的原始记录；对其中记录修改标注时会锁定并恢复显示。";
        folded.SetResourceReference(Control.ForegroundProperty,"InkSecondary");
        first.Children.Add(folded);
        manage=UiHelpers.AsyncButton("管理发言方",c.ManageSpeakersAsync,c,"GhostButton");
        manage.Name="ManageSpeakersButton";manage.ToolTip="为当前会话新增最多 5 个自定义发言方";
        manage.Padding=new Thickness(8,4,8,4);manage.Margin=new Thickness(0,0,0,4);
        first.Children.Add(manage);
        stack.Children.Add(first);

        var second=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        counts.BindFg("InkMuted");counts.Margin=new Thickness(0,2,10,0);second.Children.Add(counts);
        selectAll=UiHelpers.Button("全选",()=>{timeline.SelectVisibleCompleted();RefreshSelection();},"SecondaryButton");
        selectAll.Name="SelectFilteredEntriesButton";selectAll.ToolTip="全选当前筛选结果中已完成的记录 (Ctrl+A)";
        clearSelection=UiHelpers.Button("取消选择",()=>{timeline.UnselectAll();RefreshSelection();},"GhostButton");
        clearSelection.Name="ClearBatchSelectionButton";
        foreach(var b in new[]{selectAll,clearSelection}){b.FontSize=11.5;b.Padding=new Thickness(7,3,7,3);b.Margin=new Thickness(0,2,5,0);second.Children.Add(b);}
        var label=UiHelpers.Text("改为",11.5,"InkSecondary");label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(4,2,5,0);second.Children.Add(label);
        target.Margin=new Thickness(0,2,6,0);second.Children.Add(target);
        apply=UiHelpers.AsyncButton("批量标注",ApplyAsync,c,"PrimaryButton");
        apply.Name="ApplyBatchSpeakerButton";apply.FontSize=11.5;apply.Padding=new Thickness(9,4,9,4);apply.Margin=new Thickness(0,2,0,0);second.Children.Add(apply);
        stack.Children.Add(second);

        filter.SelectionChanged+=(_,_)=>ApplyFilter();
        folded.Checked+=(_,_)=>ApplyFilter();folded.Unchecked+=(_,_)=>ApplyFilter();
        target.SelectionChanged+=(_,_)=>RefreshSelection();
        timeline.SelectionChanged+=(_,_)=>RefreshSelection();
        c.View.PropertyChanged+=(_,_)=>Refresh();
        c.StatusChanged+=Refresh;
        Refresh();
    }
    private void ApplyFilter()
    {
        if(synchronizing||busy)return;
        timeline.UnselectAll();
        c.View.SetSpeakerFilter((filter.SelectedItem as FilterItem)?.Choice,folded.IsChecked==true);
        RefreshSelection();
    }
    private void Refresh()
    {
        synchronizing=true;
        try
        {
            bool changedSession=sessionId!=c.View.SessionId;
            if(changedSession){sessionId=c.View.SessionId;timeline.UnselectAll();}
            var roles=c.View.SpeakerOptions;
            if(changedSession||!known.SequenceEqual(roles))
            {
                var prior=changedSession?null:target.SelectedItem as SpeakerChoice;
                known=roles.ToArray();
                filter.ItemsSource=new[]{new FilterItem(null)}.Concat(known.Select(r=>new FilterItem(r))).ToArray();
                target.ItemsSource=known;
                target.SelectedItem=known.FirstOrDefault(r=>Equals(r,prior))??known.FirstOrDefault(r=>r.Role==SpeakerRole.Me);
            }
            var chosen=filter.Items.OfType<FilterItem>().FirstOrDefault(i=>Equals(i.Choice,c.View.SpeakerFilter));
            if(!Equals(filter.SelectedItem,chosen))filter.SelectedItem=chosen;
            if(folded.IsChecked!=c.View.IncludeFolded)folded.IsChecked=c.View.IncludeFolded;
        }
        finally{synchronizing=false;}
        RefreshSelection();
    }
    private void RefreshSelection()
    {
        if(synchronizing)return;
        int count=c.View.WorkbenchCount,selected=timeline.SelectedCompletedEntries().Length;
        counts.Text=$"匹配 {count} 条 · 已选 {selected}";
        bool ready=!busy&&!c.SessionDeleting&&!c.Exiting&&c.View.SessionId!=null&&c.View.Snapshot!=null;
        filter.IsEnabled=ready;folded.IsEnabled=ready;manage.IsEnabled=ready;
        selectAll.IsEnabled=ready&&count>0&&selected!=count;
        clearSelection.IsEnabled=ready&&timeline.SelectedItems.Count>0;
        target.IsEnabled=ready;
        apply.IsEnabled=ready&&selected>0&&target.SelectedItem is SpeakerChoice;
    }
    private async Task ApplyAsync()
    {
        if(busy||c.View.SessionId is not string id||target.SelectedItem is not SpeakerChoice choice)return;
        // A later clipboard/OCR completion or filter change cannot expand this frozen selection.
        var entries=timeline.SelectedCompletedEntries().Where(e=>e.SessionId==id).ToArray();
        if(entries.Length==0)return;
        var ids=entries.Select(e=>e.Id).ToArray();
        int hidden=entries.Count(e=>e.IsCollapsedDuplicate);
        if(entries.Length>1||hidden>0)
        {
            string message=$"将所选 {entries.Length} 条记录标注为「{choice.Label}」？";
            if(hidden>0)message+=$"\n其中 {hidden} 条是折叠原文，实际修改标注后将锁定并恢复显示。";
            message+="\n聊天文字和原始证据不会修改。";
            var owner=Window.GetWindow(this);
            var answer=owner!=null?MessageBox.Show(owner,message,"批量标注",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)
                :MessageBox.Show(message,"批量标注",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
            if(answer!=MessageBoxResult.Yes)return;
        }
        busy=true;RefreshSelection();
        try
        {
            var result=await c.AssignSpeakersAsync(id,ids,choice);
            if(result!=null&&c.View.SessionId==id)timeline.UnselectAll();
        }
        catch(ArgumentException e){c.Toast(e.Message);}
        finally{busy=false;Refresh();}
    }
}
